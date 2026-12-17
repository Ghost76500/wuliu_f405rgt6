#include "path_planning.h"
#include "position_task.h"
#include "radar_task.h"
#include "user_lib.h"
#include "cmsis_os2.h"
#include <math.h>
#include <string.h>

/* ============================== 25格实测坐标表 ============================== */
/*
 * 蛇形方格编号（0~24），左下角启停区2(格0)为 (0, 0)，右为 X+，上为 Y+：
 *   20   21   22(暂存)  23   24
 *   19   18   17        16   15
 *   10(粗)11  12        13   14(料)
 *    9    8    7         6    5
 *    0(2) 1    2         3    4(1)
 *
 * 下表初始值按 2.4 m / 5 = 0.48 m 格心计算，实测后直接修改对应格子坐标即可。
 */
static const RadarGridCoord_t g_radar_grid_coords[RADAR_PATH_GRID_COUNT] = {
    /*  0: 启停区2   */ { 0.36f, 0.36f },
    /*  1            */ { 0.72f, 0.24f },
    /*  2            */ { 1.20f, 0.24f },
    /*  3            */ { 1.68f, 0.24f },
    /*  4: 启停区1   */ { 2.04f, 0.36f },

    /*  5            */ { 2.16f, 0.72f },
    /*  6            */ { 1.68f, 0.72f },
    /*  7            */ { 1.20f, 0.72f },
    /*  8            */ { 0.72f, 0.72f },
    /*  9            */ { 0.24f, 0.72f },

    /* 10: 粗加工区  */ { 0.36f, 1.20f }, // X:+120
    /* 11            */ { 0.72f, 1.20f },
    /* 12            */ { 1.20f, 1.20f },
    /* 13            */ { 1.68f, 1.20f },
    /* 14: 原料区    */ { 2.04f, 1.20f }, // X:-120

    /* 15            */ { 2.16f, 1.68f },
    /* 16            */ { 1.68f, 1.68f },
    /* 17            */ { 1.20f, 1.68f },
    /* 18            */ { 0.72f, 1.68f },
    /* 19            */ { 0.24f, 1.68f },

    /* 20            */ { 0.36f, 2.04f }, // X:+120 Y:-120
    /* 21            */ { 0.72f, 2.16f },
    /* 22: 暂存区    */ { 1.20f, 2.04f }, // Y:-120
    /* 23            */ { 1.68f, 2.16f },
    /* 24            */ { 2.04f, 2.04f } // X:-120 Y:-120
};

/* ============================== 预设路径表 ============================== */
/*
 * 发车前调用 RadarPath_PlanPresetRoutes() 批量填表；也可在运行前调用
 * RadarPath_ConfigurePresetRoutes() 覆盖以下默认起终点对。
 */
static RadarPresetRoute_t g_preset_routes[RADAR_PATH_PRESET_MAX] = {
    { .start_grid = 0U,  .goal_grid = 14U },
    { .start_grid = 0U,  .goal_grid = 10U },
    { .start_grid = 0U,  .goal_grid = 22U },
    { .start_grid = 4U,  .goal_grid = 14U },
    { .start_grid = 4U,  .goal_grid = 10U },
    { .start_grid = 4U,  .goal_grid = 22U },
    { .start_grid = 14U, .goal_grid = 10U },
    { .start_grid = 10U, .goal_grid = 22U },
    { .start_grid = 22U, .goal_grid = 14U },
    { .start_grid = 22U, .goal_grid = 0U  },
    { .start_grid = 22U, .goal_grid = 4U  },
    { .start_grid = 10U, .goal_grid = 14U },
    { .start_grid = 14U, .goal_grid = 22U },
    { .start_grid = 10U, .goal_grid = 0U  },
    { .start_grid = 10U, .goal_grid = 4U  },
    { .start_grid = 14U, .goal_grid = 0U  },
    { .start_grid = 14U, .goal_grid = 4U  }
};
static uint8_t g_preset_route_count = 17U;

/* ============================== 内部状态 ============================== */

#define ASTAR_GRID_DIM       5U
#define ASTAR_DIR_COUNT      4U
#define ASTAR_STATE_COUNT    (RADAR_PATH_GRID_COUNT * ASTAR_DIR_COUNT)
#define ASTAR_FLAG_UNVISITED 0U
#define ASTAR_FLAG_OPEN      1U
#define ASTAR_FLAG_CLOSED    2U
#define ASTAR_INF_COST       0xFFFFFFFFUL

typedef enum {
    RADAR_GRID_SRC_NONE = 0,
    RADAR_GRID_SRC_RADAR,
    RADAR_GRID_SRC_MANUAL
} RadarLocalGridSource_t;

static const int8_t s_astar_dcol[ASTAR_DIR_COUNT] = { 1, -1, 0,  0 };
static const int8_t s_astar_drow[ASTAR_DIR_COUNT] = { 0,  0, 1, -1 };

static osMutexId_t s_path_mutex;
static volatile RadarPathTurnMode_t s_turn_mode = RADAR_PATH_DEFAULT_TURN_MODE;
static volatile uint8_t s_selected_zone = 0U; /* 0=未确认；1/2=按键已确认的目标区 */
static bool s_persisted_grid_confirmed = false;
static volatile uint32_t s_obstacle_mask = 0U; /* bit0~bit24 对应格0~24：1=动态扫描/手动障碍，0=可通行 */
static volatile uint32_t s_static_blocked_mask =
    (RADAR_PATH_STATIC_BLOCKED_MASK & ((1UL << RADAR_PATH_GRID_COUNT) - 1UL));
static volatile bool s_local_grid_valid = false;
static RadarLocalGridSource_t s_local_grid_source = RADAR_GRID_SRC_NONE;

static uint32_t s_next_token = 0U;
static uint32_t s_persisted_seq = 0U;
static uint32_t s_grid_seq = 0U;
static uint32_t s_obstacles_seq = 0U;
static uint32_t s_cal_seq = 0U;
static uint32_t s_error_seq = 0U;

/* 大结构体及 A* 工作区全部静态放置，避免占用调用任务（尤其是 512B 栈的 KEY_TASK）栈空间。 */
static RadarSnapshot s_snapshot;
static RadarRequest s_request;
static RadarReply s_reply;
static RadarEvent s_event;
static radar_client_persisted_state_t s_last_persisted;
static radar_client_grid_result_t s_last_grid;
static radar_client_obstacle_result_t s_last_obstacles;
static radar_client_calibration_t s_last_cal;
static radar_client_error_t s_last_error;
static bool s_has_last_error = false;
static uint8_t s_last_plan_status = 0U;

static uint32_t s_astar_g[ASTAR_STATE_COUNT];
static uint32_t s_astar_f[ASTAR_STATE_COUNT];
static int8_t   s_astar_parent[ASTAR_STATE_COUNT];
static uint8_t  s_astar_flags[ASTAR_STATE_COUNT];
static uint8_t  s_astar_rev_cells[ASTAR_STATE_COUNT];
static uint8_t  s_astar_rev_dirs[ASTAR_STATE_COUNT];
static uint8_t  s_astar_fwd_cells[ASTAR_STATE_COUNT];
static uint8_t  s_astar_fwd_dirs[ASTAR_STATE_COUNT];

/* ============================== 内部辅助函数 ============================== */

static bool TickExpired(uint32_t start_tick, uint32_t timeout_ms)
{
    return (uint32_t)(osKernelGetTickCount() - start_tick) >= timeout_ms;
}

static uint32_t DefaultTimeout(uint32_t timeout_ms, uint32_t fallback_ms)
{
    return (timeout_ms == 0U) ? fallback_ms : timeout_ms;
}

static void InvalidatePresetRoutesLocked(void)
{
    for (uint8_t i = 0U; i < g_preset_route_count; ++i) {
        g_preset_routes[i].valid = false;
        g_preset_routes[i].waypoint_count = 0U;
        g_preset_routes[i].plan_status = 0xFFU;
    }
}

static uint32_t BuildObstacleMaskFromIds(const uint8_t *grid_ids, uint8_t count)
{
    uint32_t mask = 0U;

    if (grid_ids == NULL) {
        return 0U;
    }
    for (uint8_t i = 0U; i < count; ++i) {
        if (grid_ids[i] < RADAR_PATH_GRID_COUNT) {
            mask |= (1UL << grid_ids[i]);
        }
    }
    return mask;
}

static void SetObstaclesLocked(const uint8_t *grid_ids,
                               uint8_t count,
                               RadarLocalGridSource_t source)
{
    uint32_t new_mask = BuildObstacleMaskFromIds(grid_ids, count);

    if (!s_local_grid_valid || new_mask != s_obstacle_mask) {
        InvalidatePresetRoutesLocked();
    }
    s_obstacle_mask = new_mask;
    s_local_grid_valid = true;
    s_local_grid_source = source;
}

static void ClearRadarObstaclesLocked(void)
{
    if (s_local_grid_source == RADAR_GRID_SRC_MANUAL) {
        return;
    }
    if (s_local_grid_valid || s_obstacle_mask != 0U) {
        InvalidatePresetRoutesLocked();
    }
    s_obstacle_mask = 0U;
    s_local_grid_valid = false;
    s_local_grid_source = RADAR_GRID_SRC_NONE;
}

static RadarPathStatus_t CheckSnapshotHealth(const RadarSnapshot *snap)
{
    if (snap->result_delivery_failed) {
        return RADAR_PATH_ERR_DELIVERY_FAILED;
    }
    if (snap->stop == STOP_FAILED) {
        return RADAR_PATH_ERR_STOP_FAILED;
    }
    if (snap->stop == STOP_PENDING || snap->stop == STOP_WAIT_RESULT) {
        return RADAR_PATH_ERR_BUSY;
    }
    return RADAR_PATH_OK;
}

static void ConsumeEventsLocked(void)
{
    uint8_t processed = 0U;

    while (processed < 8U && RadarBridge_GetEvent(&s_event)) {
        switch (s_event.type) {
        case EVENT_PERSISTED:
            s_last_persisted = s_event.data.persisted;
            ++s_persisted_seq;
            s_persisted_grid_confirmed = s_last_persisted.grid_result_valid;
            if (s_local_grid_source != RADAR_GRID_SRC_MANUAL) {
                if (s_last_persisted.grid_result_valid) {
                    SetObstaclesLocked(s_last_persisted.grid_ids,
                                       s_last_persisted.grid_count,
                                       RADAR_GRID_SRC_RADAR);
                } else {
                    ClearRadarObstaclesLocked();
                }
            }
            break;

        case EVENT_GRID:
            s_last_grid = s_event.data.grid;
            ++s_grid_seq;
            break;

        case EVENT_OBSTACLES:
            s_last_obstacles = s_event.data.obstacles;
            ++s_obstacles_seq;
            break;

        case EVENT_CALIBRATION:
            s_last_cal = s_event.data.calibration;
            ++s_cal_seq;
            break;

        case EVENT_ERROR:
            s_last_error = s_event.data.error;
            s_has_last_error = true;
            ++s_error_seq;
            s_persisted_grid_confirmed = false;
            if (s_last_error.operation == RADAR_CLIENT_OPERATION_GRID_SCAN) {
                ClearRadarObstaclesLocked();
            }
            break;

        case EVENT_PATH:
        default:
            break;
        }
        ++processed;
    }
}

static void DrainRepliesLocked(void)
{
    while (RadarBridge_GetReply(&s_reply)) {
        /* 丢弃旧事务残留回复 */
    }
}

static RadarPathStatus_t RequireZoneReadyLocked(void)
{
    uint8_t target_zone = s_selected_zone;
    RadarPathStatus_t health;

    if (target_zone != (uint8_t)RADAR_CLIENT_ZONE_1 &&
        target_zone != (uint8_t)RADAR_CLIENT_ZONE_2) {
        return RADAR_PATH_ERR_ZONE_NOT_CONFIRMED;
    }

    if (!RadarBridge_GetSnapshot(&s_snapshot)) {
        return RADAR_PATH_ERR_NOT_CONNECTED;
    }
    health = CheckSnapshotHealth(&s_snapshot);
    if (health != RADAR_PATH_OK) {
        return health;
    }
    if (!s_snapshot.client.connected) {
        s_persisted_grid_confirmed = false;
        return RADAR_PATH_ERR_NOT_CONNECTED;
    }
    if (!s_snapshot.client.ready || s_snapshot.client.selected_zone != target_zone) {
        s_persisted_grid_confirmed = false;
        return RADAR_PATH_ERR_ZONE_NOT_CONFIRMED;
    }
    return RADAR_PATH_OK;
}

static RadarPathStatus_t SubmitAndWaitAcceptedLocked(RequestType type,
                                                     uint8_t zone,
                                                     uint8_t start_grid,
                                                     uint8_t goal_grid,
                                                     bool allow_not_ready_retry,
                                                     uint32_t start_tick,
                                                     uint32_t timeout_ms)
{
    for (;;) {
        uint32_t token;
        bool got_reply = false;

        if (!RadarBridge_GetSnapshot(&s_snapshot)) {
            return RADAR_PATH_ERR_NOT_CONNECTED;
        }
        RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
        if (health != RADAR_PATH_OK) {
            return health;
        }
        if (!s_snapshot.client.connected) {
            s_persisted_grid_confirmed = false;
            return RADAR_PATH_ERR_NOT_CONNECTED;
        }

        memset(&s_request, 0, sizeof(s_request));
        token = ++s_next_token;
        s_request.token = token;
        s_request.type = type;
        s_request.zone = zone;
        s_request.start = start_grid;
        s_request.goal = goal_grid;

        if (!RadarBridge_Submit(&s_request)) {
            if (TickExpired(start_tick, timeout_ms)) {
                return RADAR_PATH_ERR_TIMEOUT;
            }
            osDelay(5);
            continue;
        }

        while (!got_reply) {
            ConsumeEventsLocked();

            while (RadarBridge_GetReply(&s_reply)) {
                if (s_reply.token == token) {
                    got_reply = true;
                    break;
                }
            }

            if (got_reply) {
                switch (s_reply.code) {
                case REPLY_ACCEPTED:
                    return RADAR_PATH_OK;

                case REPLY_BUSY:
                case REPLY_QUEUE_FULL:
                    break;

                case REPLY_NOT_READY:
                    if (!allow_not_ready_retry) {
                        return RADAR_PATH_ERR_ZONE_NOT_CONFIRMED;
                    }
                    break;

                case REPLY_NO_SAVED_GRID:
                    return RADAR_PATH_ERR_NO_SAVED_GRID;

                case REPLY_CANCELED:
                    return RADAR_PATH_ERR_CANCELED;

                case REPLY_EXPIRED:
                    return RADAR_PATH_ERR_TIMEOUT;

                case REPLY_BAD_PARAMETER:
                default:
                    return RADAR_PATH_ERR_REJECTED;
                }
            }

            if (TickExpired(start_tick, timeout_ms)) {
                return RADAR_PATH_ERR_TIMEOUT;
            }
            osDelay(5);
        }

        /* 明确可重试的拒绝（BUSY/QUEUE_FULL/握手过渡期 NOT_READY）：短延时后重试。 */
        if (TickExpired(start_tick, timeout_ms)) {
            return (s_reply.code == REPLY_BUSY) ? RADAR_PATH_ERR_BUSY : RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(10);
    }
}

static void SendStopOnFailureLocked(void)
{
    uint32_t stop_tick = osKernelGetTickCount();
    if (!RadarBridge_Stop()) {
        return;
    }
    while (!TickExpired(stop_tick, RADAR_PATH_STOP_TIMEOUT_MS)) {
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            if (s_snapshot.stop == STOP_CONFIRMED || s_snapshot.stop == STOP_FAILED) {
                break;
            }
        }
        osDelay(5);
    }
    ConsumeEventsLocked();
}

static RadarPathStatus_t EnsureGridValidLocked(uint32_t timeout_ms,
                                               radar_client_persisted_state_t *out_persisted)
{
    uint32_t start_tick = osKernelGetTickCount();
    uint32_t base_persisted_seq;
    uint32_t base_err_seq;
    RadarPathStatus_t status;

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_READ_STATE_TIMEOUT_MS);

    status = RequireZoneReadyLocked();
    if (status != RADAR_PATH_OK) {
        return status;
    }

    ConsumeEventsLocked();
    DrainRepliesLocked();
    base_persisted_seq = s_persisted_seq;
    base_err_seq = s_error_seq;

    status = SubmitAndWaitAcceptedLocked(REQ_READ_STATE, s_selected_zone, 0U, 0U,
                                         false, start_tick, timeout_ms);
    if (status != RADAR_PATH_OK) {
        return status;
    }

    for (;;) {
        ConsumeEventsLocked();

        if (s_error_seq > base_err_seq) {
            return RADAR_PATH_ERR_RADAR_ERROR;
        }
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                return health;
            }
            if (!s_snapshot.client.connected) {
                s_persisted_grid_confirmed = false;
                return RADAR_PATH_ERR_NOT_CONNECTED;
            }
            if (s_persisted_seq > base_persisted_seq && !s_snapshot.client.busy) {
                if (out_persisted != NULL) {
                    *out_persisted = s_last_persisted;
                }
                if (!s_last_persisted.grid_result_valid) {
                    s_local_grid_source = RADAR_GRID_SRC_NONE;
                    ClearRadarObstaclesLocked();
                    return RADAR_PATH_ERR_NO_SAVED_GRID;
                }
                SetObstaclesLocked(s_last_persisted.grid_ids,
                                   s_last_persisted.grid_count,
                                   RADAR_GRID_SRC_RADAR);
                return RADAR_PATH_OK;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(5);
    }
}

static void GridToColRow(uint8_t grid_id, uint8_t *out_col, uint8_t *out_row)
{
    uint8_t row = (uint8_t)(grid_id / ASTAR_GRID_DIM);
    uint8_t rem = (uint8_t)(grid_id % ASTAR_GRID_DIM);
    uint8_t col = ((row & 1U) == 0U) ? rem : (uint8_t)(ASTAR_GRID_DIM - 1U - rem);

    *out_col = col;
    *out_row = row;
}

static uint8_t ColRowToGrid(uint8_t col, uint8_t row)
{
    uint8_t offset = ((row & 1U) == 0U) ? col : (uint8_t)(ASTAR_GRID_DIM - 1U - col);
    return (uint8_t)(row * ASTAR_GRID_DIM + offset);
}

static bool IsObstacleGrid(uint32_t obstacle_mask, uint8_t grid_id)
{
    return (obstacle_mask & (1UL << grid_id)) != 0U;
}

static uint32_t CalcProximityPenalty(uint32_t obstacle_mask, uint8_t col, uint8_t row)
{
    uint32_t adj_count = 0U;

    for (uint8_t d = 0U; d < ASTAR_DIR_COUNT; ++d) {
        int8_t nc = (int8_t)col + s_astar_dcol[d];
        int8_t nr = (int8_t)row + s_astar_drow[d];
        if (nc >= 0 && nc < (int8_t)ASTAR_GRID_DIM &&
            nr >= 0 && nr < (int8_t)ASTAR_GRID_DIM) {
            uint8_t nb_grid = ColRowToGrid((uint8_t)nc, (uint8_t)nr);
            if (IsObstacleGrid(obstacle_mask, nb_grid)) {
                ++adj_count;
            }
        }
    }
    return adj_count * (uint32_t)RADAR_PATH_ASTAR_PROXIMITY_COST;
}

static uint32_t AStarHeuristic(uint8_t col,
                               uint8_t row,
                               uint8_t dir,
                               uint8_t goal_col,
                               uint8_t goal_row)
{
    uint8_t dx = (col > goal_col) ? (uint8_t)(col - goal_col) : (uint8_t)(goal_col - col);
    uint8_t dy = (row > goal_row) ? (uint8_t)(row - goal_row) : (uint8_t)(goal_row - row);
    uint32_t h = (uint32_t)(dx + dy) * (uint32_t)RADAR_PATH_ASTAR_STEP_COST;
    bool straight_ahead;

    if (dx == 0U && dy == 0U) {
        return 0U;
    }

    if (dir == 0U) {
        straight_ahead = (dy == 0U && goal_col > col);
    } else if (dir == 1U) {
        straight_ahead = (dy == 0U && goal_col < col);
    } else if (dir == 2U) {
        straight_ahead = (dx == 0U && goal_row > row);
    } else {
        straight_ahead = (dx == 0U && goal_row < row);
    }

    if (!straight_ahead) {
        h += (uint32_t)RADAR_PATH_ASTAR_TURN_COST;
    }
    return h;
}

static RadarPathStatus_t EnsureObstaclesAvailableLocked(uint32_t timeout_ms)
{
    if (s_local_grid_valid) {
        return RADAR_PATH_OK;
    }

#if (RADAR_PATH_REQUIRE_VALID_GRID == 0U)
    (void)timeout_ms;
    return RADAR_PATH_OK;
#else
    return EnsureGridValidLocked(timeout_ms, NULL);
#endif
}

static RadarPathStatus_t PlanPathLocalAStarLocked(uint8_t start_grid,
                                                   uint8_t goal_grid,
                                                   uint32_t obstacle_mask,
                                                   RadarPresetRoute_t *out_route)
{
    uint8_t start_col = 0U;
    uint8_t start_row = 0U;
    uint8_t goal_col = 0U;
    uint8_t goal_row = 0U;
    int16_t found_goal_state = -1;

    if (IsObstacleGrid(obstacle_mask, start_grid)) {
        out_route->plan_status = 2U;
        s_last_plan_status = 2U;
        return RADAR_PATH_ERR_PLAN_STATUS;
    }
    if (IsObstacleGrid(obstacle_mask, goal_grid)) {
        out_route->plan_status = 3U;
        s_last_plan_status = 3U;
        return RADAR_PATH_ERR_PLAN_STATUS;
    }
    if (start_grid == goal_grid) {
        out_route->plan_status = 0U;
        out_route->waypoint_count = 0U;
        out_route->valid = true;
        s_last_plan_status = 0U;
        return RADAR_PATH_OK;
    }

    GridToColRow(start_grid, &start_col, &start_row);
    GridToColRow(goal_grid, &goal_col, &goal_row);

    for (uint8_t i = 0U; i < ASTAR_STATE_COUNT; ++i) {
        s_astar_g[i] = ASTAR_INF_COST;
        s_astar_f[i] = ASTAR_INF_COST;
        s_astar_parent[i] = -1;
        s_astar_flags[i] = ASTAR_FLAG_UNVISITED;
    }

    for (uint8_t d = 0U; d < ASTAR_DIR_COUNT; ++d) {
        int8_t nc = (int8_t)start_col + s_astar_dcol[d];
        int8_t nr = (int8_t)start_row + s_astar_drow[d];
        if (nc < 0 || nc >= (int8_t)ASTAR_GRID_DIM ||
            nr < 0 || nr >= (int8_t)ASTAR_GRID_DIM) {
            continue;
        }
        uint8_t nb_grid = ColRowToGrid((uint8_t)nc, (uint8_t)nr);
        if (IsObstacleGrid(obstacle_mask, nb_grid)) {
            continue;
        }
        uint8_t st = (uint8_t)(nb_grid * ASTAR_DIR_COUNT + d);
        uint32_t g = (uint32_t)RADAR_PATH_ASTAR_STEP_COST +
                     CalcProximityPenalty(obstacle_mask, (uint8_t)nc, (uint8_t)nr);
        uint32_t h = AStarHeuristic((uint8_t)nc, (uint8_t)nr, d, goal_col, goal_row);

        s_astar_g[st] = g;
        s_astar_f[st] = g + h;
        s_astar_parent[st] = -1;
        s_astar_flags[st] = ASTAR_FLAG_OPEN;
    }

    for (;;) {
        int16_t best_state = -1;
        uint32_t best_f = ASTAR_INF_COST;
        uint32_t best_h = ASTAR_INF_COST;

        for (uint8_t i = 0U; i < ASTAR_STATE_COUNT; ++i) {
            if (s_astar_flags[i] == ASTAR_FLAG_OPEN) {
                uint32_t f = s_astar_f[i];
                uint32_t h = f - s_astar_g[i];
                if (f < best_f || (f == best_f && h < best_h)) {
                    best_f = f;
                    best_h = h;
                    best_state = (int16_t)i;
                }
            }
        }

        if (best_state < 0) {
            out_route->plan_status = 4U;
            s_last_plan_status = 4U;
            return RADAR_PATH_ERR_PLAN_STATUS;
        }

        uint8_t cur = (uint8_t)best_state;
        uint8_t cur_grid = (uint8_t)(cur / ASTAR_DIR_COUNT);
        uint8_t cur_dir = (uint8_t)(cur % ASTAR_DIR_COUNT);
        s_astar_flags[cur] = ASTAR_FLAG_CLOSED;

        if (cur_grid == goal_grid) {
            found_goal_state = best_state;
            break;
        }

        uint8_t cur_col = 0U;
        uint8_t cur_row = 0U;
        GridToColRow(cur_grid, &cur_col, &cur_row);

        for (uint8_t d_out = 0U; d_out < ASTAR_DIR_COUNT; ++d_out) {
            /* 禁止立刻原地掉头回到父节点，防止无意义环路。 */
            if (d_out == (cur_dir ^ 1U)) {
                continue;
            }
            int8_t nc = (int8_t)cur_col + s_astar_dcol[d_out];
            int8_t nr = (int8_t)cur_row + s_astar_drow[d_out];
            if (nc < 0 || nc >= (int8_t)ASTAR_GRID_DIM ||
                nr < 0 || nr >= (int8_t)ASTAR_GRID_DIM) {
                continue;
            }
            uint8_t nb_grid = ColRowToGrid((uint8_t)nc, (uint8_t)nr);
            if (IsObstacleGrid(obstacle_mask, nb_grid)) {
                continue;
            }
            uint8_t next_st = (uint8_t)(nb_grid * ASTAR_DIR_COUNT + d_out);
            if (s_astar_flags[next_st] == ASTAR_FLAG_CLOSED) {
                continue;
            }

            uint32_t turn_cost = (d_out == cur_dir) ? 0U : (uint32_t)RADAR_PATH_ASTAR_TURN_COST;
            uint32_t new_g = s_astar_g[cur] + (uint32_t)RADAR_PATH_ASTAR_STEP_COST +
                             turn_cost + CalcProximityPenalty(obstacle_mask, (uint8_t)nc, (uint8_t)nr);

            if (s_astar_flags[next_st] == ASTAR_FLAG_UNVISITED || new_g < s_astar_g[next_st]) {
                uint32_t h = AStarHeuristic((uint8_t)nc, (uint8_t)nr, d_out, goal_col, goal_row);
                s_astar_g[next_st] = new_g;
                s_astar_f[next_st] = new_g + h;
                s_astar_parent[next_st] = (int8_t)cur;
                s_astar_flags[next_st] = ASTAR_FLAG_OPEN;
            }
        }
    }

    uint8_t len = 0U;
    int8_t trace = (int8_t)found_goal_state;
    while (trace >= 0) {
        if (len >= ASTAR_STATE_COUNT) {
            out_route->plan_status = 6U;
            s_last_plan_status = 6U;
            return RADAR_PATH_ERR_PLAN_STATUS;
        }
        s_astar_rev_cells[len] = (uint8_t)((uint8_t)trace / ASTAR_DIR_COUNT);
        s_astar_rev_dirs[len] = (uint8_t)((uint8_t)trace % ASTAR_DIR_COUNT);
        ++len;
        trace = s_astar_parent[(uint8_t)trace];
    }

    for (uint8_t i = 0U; i < len; ++i) {
        uint8_t rev_idx = (uint8_t)(len - 1U - i);
        s_astar_fwd_cells[i] = s_astar_rev_cells[rev_idx];
        s_astar_fwd_dirs[i] = s_astar_rev_dirs[rev_idx];
    }

    /* 压缩同直线中间格，只保存拐点和最终终点，与 Chassis_GoTo_Pos 完全对齐。 */
    uint8_t wp_count = 0U;
    for (uint8_t i = 0U; i < len; ++i) {
        bool is_last = ((uint8_t)(i + 1U) == len);
        if (is_last || s_astar_fwd_dirs[i] != s_astar_fwd_dirs[i + 1U]) {
            if (wp_count >= RADAR_CLIENT_MAX_WAYPOINTS) {
                out_route->plan_status = 6U;
                s_last_plan_status = 6U;
                return RADAR_PATH_ERR_PLAN_STATUS;
            }
            out_route->waypoints[wp_count++] = s_astar_fwd_cells[i];
        }
    }

    out_route->waypoint_count = wp_count;
    out_route->plan_status = 0U;
    out_route->valid = true;
    s_last_plan_status = 0U;
    return RADAR_PATH_OK;
}

static RadarPathStatus_t PlanSingleLocked(uint8_t start_grid,
                                          uint8_t goal_grid,
                                          RadarPresetRoute_t *out_route,
                                          uint32_t timeout_ms)
{
    RadarPathStatus_t status;

    if (out_route == NULL) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }

    out_route->start_grid = start_grid;
    out_route->goal_grid = goal_grid;
    out_route->waypoint_count = 0U;
    out_route->plan_status = 0xFFU;
    out_route->valid = false;

    if (start_grid >= RADAR_PATH_GRID_COUNT || goal_grid >= RADAR_PATH_GRID_COUNT) {
        out_route->plan_status = 5U;
        s_last_plan_status = 5U;
        return RADAR_PATH_ERR_INVALID_PARAM;
    }

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_READ_STATE_TIMEOUT_MS);
    status = EnsureObstaclesAvailableLocked(timeout_ms);
    if (status != RADAR_PATH_OK) {
        if (status == RADAR_PATH_ERR_NO_SAVED_GRID) {
            out_route->plan_status = 1U;
            s_last_plan_status = 1U;
        }
        return status;
    }

    return PlanPathLocalAStarLocked(start_grid,
                                    goal_grid,
                                    s_obstacle_mask | s_static_blocked_mask,
                                    out_route);
}

static fp32 CalcSegmentYaw(fp32 from_x, fp32 from_y, fp32 to_x, fp32 to_y, fp32 fallback_yaw)
{
    fp32 dx = to_x - from_x;
    fp32 dy = to_y - from_y;

    if ((dx * dx + dy * dy) < 1e-4f) {
        return fallback_yaw;
    }
    return rad_format(atan2f(dy, dx) - RADAR_PATH_HEADING_ZERO_OFFSET);
}

/*
 * 前进/倒车均可的段朝向选择：在“车头朝行进方向”和“车尾朝行进方向”中取转角更小者。
 * 末段若 goal_yaw 与该段平行，则直接取与 goal_yaw 一致的那个，避免终点再原地旋转；
 * 其余平局（如90°拐角）优先车头朝前。
 */
static fp32 CalcSegmentYawFrontBack(fp32 from_x, fp32 from_y, fp32 to_x, fp32 to_y,
                                    fp32 cur_yaw, fp32 goal_yaw, bool is_last)
{
    fp32 dx = to_x - from_x;
    fp32 dy = to_y - from_y;

    if ((dx * dx + dy * dy) < 1e-4f) {
        return cur_yaw;
    }

    fp32 front_yaw = CalcSegmentYaw(from_x, from_y, to_x, to_y, cur_yaw);
    fp32 back_yaw = rad_format(front_yaw + 3.14159265f);

    if (is_last) {
        if (fabsf(rad_format(goal_yaw - front_yaw)) <= RADAR_PATH_YAW_TURN_THRESHOLD) {
            return front_yaw;
        }
        if (fabsf(rad_format(goal_yaw - back_yaw)) <= RADAR_PATH_YAW_TURN_THRESHOLD) {
            return back_yaw;
        }
    }

    fp32 front_err = fabsf(rad_format(front_yaw - cur_yaw));
    fp32 back_err = fabsf(rad_format(back_yaw - cur_yaw));
    return (back_err + RADAR_PATH_YAW_TURN_THRESHOLD < front_err) ? back_yaw : front_yaw;
}

/* ============================== 对外接口实现 ============================== */

bool RadarPath_Init(void)
{
    if (s_path_mutex == NULL) {
        s_path_mutex = osMutexNew(NULL);
    }
    s_selected_zone = 0U;
    s_persisted_grid_confirmed = false;
    s_obstacle_mask = 0U;
    s_static_blocked_mask = (RADAR_PATH_STATIC_BLOCKED_MASK & ((1UL << RADAR_PATH_GRID_COUNT) - 1UL));
    s_local_grid_valid = false;
    s_local_grid_source = RADAR_GRID_SRC_NONE;
    s_has_last_error = false;
    s_last_plan_status = 0U;
    InvalidatePresetRoutesLocked();
    return s_path_mutex != NULL;
}

void RadarPath_SetTurnMode(RadarPathTurnMode_t mode)
{
    if (mode <= RADAR_TURN_FRONT_BACK) {
        s_turn_mode = mode;
    }
}

RadarPathTurnMode_t RadarPath_GetTurnMode(void)
{
    return s_turn_mode;
}

bool RadarPath_GetGridCoord(uint8_t grid_id, fp32 *out_x_m, fp32 *out_y_m)
{
    if (grid_id >= RADAR_PATH_GRID_COUNT || out_x_m == NULL || out_y_m == NULL) {
        return false;
    }
    *out_x_m = g_radar_grid_coords[grid_id].x_m;
    *out_y_m = g_radar_grid_coords[grid_id].y_m;
    return true;
}

bool RadarPath_IsConnected(void)
{
    RadarSnapshot snap;
    return RadarBridge_GetSnapshot(&snap) && snap.client.connected;
}

bool RadarPath_IsZoneConfirmed(uint8_t *out_zone)
{
    RadarSnapshot snap;
    uint8_t target = s_selected_zone;
    bool confirmed = false;

    if ((target == (uint8_t)RADAR_CLIENT_ZONE_1 ||
         target == (uint8_t)RADAR_CLIENT_ZONE_2) &&
        RadarBridge_GetSnapshot(&snap)) {
        confirmed = snap.client.connected &&
                    snap.client.ready &&
                    snap.client.selected_zone == target;
    }
    if (out_zone != NULL) {
        *out_zone = confirmed ? target : 0U;
    }
    return confirmed;
}

bool RadarPath_GetLastError(radar_client_error_t *out_err)
{
    if (out_err == NULL || !s_has_last_error) {
        return false;
    }
    *out_err = s_last_error;
    return true;
}

bool RadarPath_GetLastPlanStatus(uint8_t *out_path_status)
{
    if (out_path_status == NULL) {
        return false;
    }
    *out_path_status = s_last_plan_status;
    return true;
}

RadarPathStatus_t RadarPath_SelectZone(uint8_t zone, uint32_t timeout_ms)
{
    uint32_t start_tick = osKernelGetTickCount();
    uint32_t base_err_seq;
    RadarPathStatus_t status;

    if (zone != (uint8_t)RADAR_CLIENT_ZONE_1 &&
        zone != (uint8_t)RADAR_CLIENT_ZONE_2) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }
    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_SELECT_TIMEOUT_MS);

    if (osMutexAcquire(s_path_mutex, timeout_ms) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    s_persisted_grid_confirmed = false;

    /* 等待串口与雷达完成初始 HELLO 握手。 */
    for (;;) {
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                osMutexRelease(s_path_mutex);
                return health;
            }
            if (s_snapshot.client.connected) {
                break;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_NOT_CONNECTED;
        }
        osDelay(10);
    }

    ConsumeEventsLocked();
    DrainRepliesLocked();

    /* 如果雷达重连后已经恢复为相同的有效区域，则直接确认，不重复发送 SELECT_ZONE。 */
    if (s_snapshot.client.ready &&
        s_snapshot.client.selected_zone == zone &&
        !s_snapshot.client.busy) {
        if (s_selected_zone != zone) {
            ClearRadarObstaclesLocked();
        }
        s_selected_zone = zone;
        osMutexRelease(s_path_mutex);
        return RADAR_PATH_OK;
    }

    ClearRadarObstaclesLocked();
    base_err_seq = s_error_seq;
    status = SubmitAndWaitAcceptedLocked(REQ_SELECT_ZONE, zone, 0U, 0U,
                                         true, start_tick, timeout_ms);
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    for (;;) {
        ConsumeEventsLocked();

        if (s_error_seq > base_err_seq) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_RADAR_ERROR;
        }
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                osMutexRelease(s_path_mutex);
                return health;
            }
            if (!s_snapshot.client.connected) {
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_ERR_NOT_CONNECTED;
            }
            if (s_snapshot.client.ready &&
                s_snapshot.client.selected_zone == zone &&
                !s_snapshot.client.busy) {
                s_selected_zone = zone;
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_OK;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(10);
    }
}

RadarPathStatus_t RadarPath_Calibrate(uint32_t timeout_ms,
                                      radar_client_calibration_t *out_cal)
{
    uint32_t start_tick = osKernelGetTickCount();
    uint32_t base_cal_seq;
    uint32_t base_persisted_seq;
    uint32_t base_err_seq;
    RadarPathStatus_t status;

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_CALIBRATE_TIMEOUT_MS);

    if (osMutexAcquire(s_path_mutex, timeout_ms) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    status = RequireZoneReadyLocked();
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    s_persisted_grid_confirmed = false;
    ConsumeEventsLocked();
    DrainRepliesLocked();
    base_cal_seq = s_cal_seq;
    base_persisted_seq = s_persisted_seq;
    base_err_seq = s_error_seq;

    status = SubmitAndWaitAcceptedLocked(REQ_CALIBRATE, s_selected_zone, 0U, 0U,
                                         false, start_tick, timeout_ms);
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    for (;;) {
        ConsumeEventsLocked();

        if (s_error_seq > base_err_seq) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_RADAR_ERROR;
        }
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                osMutexRelease(s_path_mutex);
                return health;
            }
            if (!s_snapshot.client.connected) {
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_ERR_NOT_CONNECTED;
            }
            if (s_cal_seq > base_cal_seq &&
                s_persisted_seq > base_persisted_seq &&
                s_last_cal.pose.zone == s_selected_zone &&
                s_last_persisted.source_zone == s_selected_zone &&
                !s_snapshot.client.busy) {
                if (out_cal != NULL) {
                    *out_cal = s_last_cal;
                }
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_OK;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            SendStopOnFailureLocked();
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(10);
    }
}

RadarPathStatus_t RadarPath_GridScan(uint32_t timeout_ms,
                                     radar_client_grid_result_t *out_grid)
{
    uint32_t start_tick = osKernelGetTickCount();
    uint32_t base_grid_seq;
    uint32_t base_err_seq;
    RadarPathStatus_t status;

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_GRID_SCAN_TIMEOUT_MS);

    if (osMutexAcquire(s_path_mutex, timeout_ms) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    status = RequireZoneReadyLocked();
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    s_persisted_grid_confirmed = false;
    ClearRadarObstaclesLocked();
    ConsumeEventsLocked();
    DrainRepliesLocked();
    base_grid_seq = s_grid_seq;
    base_err_seq = s_error_seq;

    status = SubmitAndWaitAcceptedLocked(REQ_GRID_SCAN, s_selected_zone, 0U, 0U,
                                         false, start_tick, timeout_ms);
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    for (;;) {
        ConsumeEventsLocked();

        if (s_error_seq > base_err_seq) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_RADAR_ERROR;
        }
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                osMutexRelease(s_path_mutex);
                return health;
            }
            if (!s_snapshot.client.connected) {
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_ERR_NOT_CONNECTED;
            }
            if (s_grid_seq > base_grid_seq && !s_snapshot.client.busy) {
                SetObstaclesLocked(s_last_grid.grid_ids, s_last_grid.count,
                                   RADAR_GRID_SRC_RADAR);
                s_persisted_grid_confirmed = true;
                if (out_grid != NULL) {
                    *out_grid = s_last_grid;
                }
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_OK;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            SendStopOnFailureLocked();
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(10);
    }
}

RadarPathStatus_t RadarPath_ScanOnce(uint32_t timeout_ms,
                                     radar_client_obstacle_result_t *out_obstacles)
{
    uint32_t start_tick = osKernelGetTickCount();
    uint32_t base_obs_seq;
    uint32_t base_err_seq;
    RadarPathStatus_t status;

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_SCAN_ONCE_TIMEOUT_MS);

    if (osMutexAcquire(s_path_mutex, timeout_ms) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    status = RequireZoneReadyLocked();
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    ConsumeEventsLocked();
    DrainRepliesLocked();
    base_obs_seq = s_obstacles_seq;
    base_err_seq = s_error_seq;

    status = SubmitAndWaitAcceptedLocked(REQ_SCAN_ONCE, s_selected_zone, 0U, 0U,
                                         false, start_tick, timeout_ms);
    if (status != RADAR_PATH_OK) {
        osMutexRelease(s_path_mutex);
        return status;
    }

    for (;;) {
        ConsumeEventsLocked();

        if (s_error_seq > base_err_seq) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_RADAR_ERROR;
        }
        if (RadarBridge_GetSnapshot(&s_snapshot)) {
            RadarPathStatus_t health = CheckSnapshotHealth(&s_snapshot);
            if (health != RADAR_PATH_OK) {
                osMutexRelease(s_path_mutex);
                return health;
            }
            if (!s_snapshot.client.connected) {
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_ERR_NOT_CONNECTED;
            }
            if (s_obstacles_seq > base_obs_seq && !s_snapshot.client.busy) {
                if (out_obstacles != NULL) {
                    *out_obstacles = s_last_obstacles;
                }
                osMutexRelease(s_path_mutex);
                return RADAR_PATH_OK;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            SendStopOnFailureLocked();
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(10);
    }
}

RadarPathStatus_t RadarPath_EnsureGridValid(uint32_t timeout_ms,
                                            radar_client_persisted_state_t *out_persisted)
{
    uint32_t effective_timeout = DefaultTimeout(timeout_ms, RADAR_PATH_READ_STATE_TIMEOUT_MS);
    RadarPathStatus_t status;

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, effective_timeout) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    status = EnsureGridValidLocked(effective_timeout, out_persisted);
    osMutexRelease(s_path_mutex);
    return status;
}

RadarPathStatus_t RadarPath_PlanSingle(uint8_t start_grid,
                                       uint8_t goal_grid,
                                       RadarPresetRoute_t *out_route,
                                       uint32_t timeout_ms)
{
    uint32_t effective_timeout = DefaultTimeout(timeout_ms, RADAR_PATH_PLAN_TIMEOUT_MS);
    uint32_t lock_timeout = effective_timeout + RADAR_PATH_READ_STATE_TIMEOUT_MS;
    RadarPathStatus_t status;

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, lock_timeout) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    status = PlanSingleLocked(start_grid, goal_grid, out_route, effective_timeout);
    osMutexRelease(s_path_mutex);
    return status;
}

RadarPathStatus_t RadarPath_PlanAll(RadarPresetRoute_t *routes,
                                    uint8_t count,
                                    uint32_t per_segment_timeout_ms,
                                    uint8_t *out_failed_index)
{
    uint32_t seg_timeout = DefaultTimeout(per_segment_timeout_ms, RADAR_PATH_PLAN_TIMEOUT_MS);
    RadarPathStatus_t status;
    RadarPathStatus_t first_plan_err = RADAR_PATH_OK;
    uint8_t first_failed_idx = 0U;
    uint8_t first_failed_plan_status = 0U;

    if (routes == NULL || count == 0U) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }
    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, osWaitForever) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    for (uint8_t i = 0U; i < count; ++i) {
        routes[i].valid = false;
        routes[i].waypoint_count = 0U;
        routes[i].plan_status = 0xFFU;
    }

    /* 批量规划前若本地尚无有效障碍图，则向雷达读一次 Flash 保存状态。 */
    status = EnsureObstaclesAvailableLocked(RADAR_PATH_READ_STATE_TIMEOUT_MS);
    if (status != RADAR_PATH_OK) {
        if (status == RADAR_PATH_ERR_NO_SAVED_GRID) {
            s_last_plan_status = 1U;
        }
        if (out_failed_index != NULL) {
            *out_failed_index = 0U;
        }
        osMutexRelease(s_path_mutex);
        return status;
    }

    for (uint8_t i = 0U; i < count; ++i) {
        status = PlanSingleLocked(routes[i].start_grid, routes[i].goal_grid,
                                  &routes[i], seg_timeout);
        if (status == RADAR_PATH_ERR_PLAN_STATUS) {
            /* 单段起终点被占或不可达时保留状态并继续规划其余段，避免有效路线被跳过。 */
            if (first_plan_err == RADAR_PATH_OK) {
                first_plan_err = status;
                first_failed_idx = i;
                first_failed_plan_status = routes[i].plan_status;
            }
            continue;
        }
        if (status != RADAR_PATH_OK) {
            if (out_failed_index != NULL) {
                *out_failed_index = i;
            }
            osMutexRelease(s_path_mutex);
            return status;
        }
    }

    if (first_plan_err != RADAR_PATH_OK) {
        s_last_plan_status = first_failed_plan_status;
        if (out_failed_index != NULL) {
            *out_failed_index = first_failed_idx;
        }
        osMutexRelease(s_path_mutex);
        return first_plan_err;
    }

    osMutexRelease(s_path_mutex);
    return RADAR_PATH_OK;
}

RadarPathStatus_t RadarPath_ConfigurePresetRoutes(const RadarRoutePair_t *pairs,
                                                  uint8_t count)
{
    if (pairs == NULL || count == 0U || count > RADAR_PATH_PRESET_MAX) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }
    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, 1000U) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    for (uint8_t i = 0U; i < count; ++i) {
        if (pairs[i].start_grid >= RADAR_PATH_GRID_COUNT ||
            pairs[i].goal_grid >= RADAR_PATH_GRID_COUNT) {
            osMutexRelease(s_path_mutex);
            return RADAR_PATH_ERR_INVALID_PARAM;
        }
    }

    memset(g_preset_routes, 0, sizeof(g_preset_routes));
    for (uint8_t i = 0U; i < count; ++i) {
        g_preset_routes[i].start_grid = pairs[i].start_grid;
        g_preset_routes[i].goal_grid = pairs[i].goal_grid;
        g_preset_routes[i].plan_status = 0xFFU;
        g_preset_routes[i].valid = false;
    }
    g_preset_route_count = count;

    osMutexRelease(s_path_mutex);
    return RADAR_PATH_OK;
}

RadarPathStatus_t RadarPath_PlanPresetRoutes(uint32_t per_segment_timeout_ms,
                                             uint8_t *out_failed_index)
{
    return RadarPath_PlanAll(g_preset_routes, g_preset_route_count,
                             per_segment_timeout_ms, out_failed_index);
}

const RadarPresetRoute_t *RadarPath_GetPresetRoutes(uint8_t *out_count)
{
    if (out_count != NULL) {
        *out_count = g_preset_route_count;
    }
    return g_preset_routes;
}

RadarPathStatus_t RadarPath_Stop(uint32_t timeout_ms)
{
    uint32_t start_tick = osKernelGetTickCount();
    RadarSnapshot snap;

    timeout_ms = DefaultTimeout(timeout_ms, RADAR_PATH_STOP_TIMEOUT_MS);
    s_persisted_grid_confirmed = false;

    if (!RadarBridge_Stop()) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    for (;;) {
        if (RadarBridge_GetSnapshot(&snap)) {
            if (snap.stop == STOP_CONFIRMED) {
                return RADAR_PATH_OK;
            }
            if (snap.stop == STOP_FAILED) {
                return RADAR_PATH_ERR_STOP_FAILED;
            }
        }
        if (TickExpired(start_tick, timeout_ms)) {
            return RADAR_PATH_ERR_TIMEOUT;
        }
        osDelay(5);
    }
}

RadarPathStatus_t RadarPath_SetLocalObstacles(const uint8_t *grid_ids, uint8_t count)
{
    uint32_t mask = 0U;

    if ((count > 0U && grid_ids == NULL) || count > RADAR_PATH_GRID_COUNT) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }
    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    for (uint8_t i = 0U; i < count; ++i) {
        if (grid_ids[i] >= RADAR_PATH_GRID_COUNT) {
            return RADAR_PATH_ERR_INVALID_PARAM;
        }
        mask |= (1UL << grid_ids[i]);
    }
    if (osMutexAcquire(s_path_mutex, 1000U) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    if (!s_local_grid_valid || mask != s_obstacle_mask) {
        InvalidatePresetRoutesLocked();
    }
    s_obstacle_mask = mask;
    s_local_grid_valid = true;
    s_local_grid_source = RADAR_GRID_SRC_MANUAL;

    osMutexRelease(s_path_mutex);
    return RADAR_PATH_OK;
}

RadarPathStatus_t RadarPath_SetObstacleMask(uint32_t obstacle_mask)
{
    uint32_t masked = obstacle_mask & ((1UL << RADAR_PATH_GRID_COUNT) - 1UL);

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, 1000U) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    if (!s_local_grid_valid || masked != s_obstacle_mask) {
        InvalidatePresetRoutesLocked();
    }
    s_obstacle_mask = masked;
    s_local_grid_valid = true;
    s_local_grid_source = RADAR_GRID_SRC_MANUAL;

    osMutexRelease(s_path_mutex);
    return RADAR_PATH_OK;
}

uint32_t RadarPath_GetObstacleMask(void)
{
    return s_obstacle_mask;
}

RadarPathStatus_t RadarPath_SetStaticBlockedMask(uint32_t blocked_mask)
{
    uint32_t masked = blocked_mask & ((1UL << RADAR_PATH_GRID_COUNT) - 1UL);

    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }
    if (osMutexAcquire(s_path_mutex, 1000U) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }

    if (masked != s_static_blocked_mask) {
        InvalidatePresetRoutesLocked();
    }
    s_static_blocked_mask = masked;

    osMutexRelease(s_path_mutex);
    return RADAR_PATH_OK;
}

uint32_t RadarPath_GetStaticBlockedMask(void)
{
    return s_static_blocked_mask;
}

uint32_t RadarPath_GetEffectiveObstacleMask(void)
{
    return s_obstacle_mask | s_static_blocked_mask;
}

bool RadarPath_HasLocalGrid(void)
{
    return s_local_grid_valid;
}

RadarPathStatus_t Chassis_GoTo_Pos(uint8_t start_grid,
                                   uint8_t goal_grid,
                                   fp32 yaw_rad,
                                   uint16_t delay_ms)
{
    RadarPresetRoute_t route_copy = {0};
    bool found = false;

    if (start_grid >= RADAR_PATH_GRID_COUNT || goal_grid >= RADAR_PATH_GRID_COUNT) {
        return RADAR_PATH_ERR_INVALID_PARAM;
    }
    if (s_path_mutex == NULL) {
        return RADAR_PATH_ERR_NOT_INIT;
    }

    /* 仅在查表/拷贝阶段持有互斥锁，跑图过程不持锁以免阻塞紧急 STOP。 */
    if (osMutexAcquire(s_path_mutex, 500U) != osOK) {
        return RADAR_PATH_ERR_MUTEX;
    }
    for (uint8_t i = 0U; i < g_preset_route_count; ++i) {
        if (g_preset_routes[i].start_grid == start_grid &&
            g_preset_routes[i].goal_grid == goal_grid &&
            g_preset_routes[i].valid) {
            route_copy = g_preset_routes[i];
            found = true;
            break;
        }
    }
    osMutexRelease(s_path_mutex);

    if (!found) {
#if (RADAR_PATH_ENABLE_ON_DEMAND_PLAN != 0U)
        RadarPathStatus_t plan_res = RadarPath_PlanSingle(start_grid, goal_grid,
                                                          &route_copy,
                                                          RADAR_PATH_PLAN_TIMEOUT_MS);
        if (plan_res != RADAR_PATH_OK) {
            return plan_res;
        }
#else
        return RADAR_PATH_ERR_ROUTE_NOT_FOUND;
#endif
    }

    fp32 prev_x = g_radar_grid_coords[start_grid].x_m;
    fp32 prev_y = g_radar_grid_coords[start_grid].y_m;
    const chassis_odometry_t *odom = get_position_data();
    fp32 cur_yaw = (odom != NULL) ? rad_format(odom->yaw) : 0.0f;
    RadarPathTurnMode_t turn_mode = s_turn_mode;

    if (route_copy.waypoint_count == 0U) {
        Chassis_Go_Pos(prev_x, prev_y, yaw_rad, delay_ms);
        return RADAR_PATH_OK;
    }

    for (uint8_t i = 0U; i < route_copy.waypoint_count; ++i) {
        uint8_t next_grid = route_copy.waypoints[i];
        if (next_grid >= RADAR_PATH_GRID_COUNT) {
            return RADAR_PATH_ERR_RADAR_ERROR;
        }

        fp32 next_x = g_radar_grid_coords[next_grid].x_m;
        fp32 next_y = g_radar_grid_coords[next_grid].y_m;
        bool is_last = ((uint8_t)(i + 1U) == route_copy.waypoint_count);
        bool allow_turn = false;
        fp32 seg_yaw = cur_yaw;

        if (turn_mode == RADAR_TURN_FRONT_BACK) {
            allow_turn = true;
            seg_yaw = CalcSegmentYawFrontBack(prev_x, prev_y, next_x, next_y,
                                              cur_yaw, yaw_rad, is_last);
        } else {
            if (turn_mode == RADAR_TURN_ALIGN_EVERY_SEGMENT) {
                allow_turn = true;
            } else if (turn_mode == RADAR_TURN_AFTER_FIRST_SEGMENT) {
                allow_turn = (i > 0U);
            }
            if (allow_turn) {
                seg_yaw = CalcSegmentYaw(prev_x, prev_y, next_x, next_y, cur_yaw);
            }
        }

        if (allow_turn) {
            if (fabsf(rad_format(seg_yaw - cur_yaw)) > RADAR_PATH_YAW_TURN_THRESHOLD) {
                Chassis_Go_Pos(prev_x, prev_y, seg_yaw, RADAR_PATH_TURN_SETTLE_MS);
                cur_yaw = seg_yaw;
            }
        }

        if (is_last && fabsf(rad_format(yaw_rad - cur_yaw)) <= RADAR_PATH_YAW_TURN_THRESHOLD) {
            Chassis_Go_Pos(next_x, next_y, yaw_rad, delay_ms);
        } else {
            Chassis_Go_Pos(next_x, next_y, cur_yaw, 0U);
        }

        prev_x = next_x;
        prev_y = next_y;
    }

    if (fabsf(rad_format(yaw_rad - cur_yaw)) > RADAR_PATH_YAW_TURN_THRESHOLD) {
        Chassis_Go_Pos(prev_x, prev_y, yaw_rad, delay_ms);
    }

    return RADAR_PATH_OK;
}

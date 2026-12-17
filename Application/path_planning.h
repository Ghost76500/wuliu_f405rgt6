/**
 * @file path_planning.h
 * @brief 雷达业务状态机、25格坐标映射及 STM32 本地 5x5 A* 路径规划执行模块
 *
 * 约定说明：
 * 1. 坐标系：左下角(启停区2，格0)为 (0, 0)，右为 X+，上为 Y+，场地范围 0~2400 mm。
 * 2. 所有 RadarBridge_Submit / GetReply / GetEvent 调用集中在本模块内部完成，
 *    并通过互斥锁串行化保护，确保全系统只有一个业务消费者访问桥接队列。
 * 3. 路径规划由 STM32 本地 5x5 A* 完成（不再向雷达下发 REQ_PATH），障碍方格来源于
 *    RadarPath_GridScan()、RadarPath_EnsureGridValid() 或本地手动注入的障碍表。
 * 4. 调用顺序：
 *      RadarPath_SelectZone(1或2, ...) ->
 *      RadarPath_Calibrate(...)        ->
 *      RadarPath_GridScan(...)         ->
 *      RadarPath_PlanPresetRoutes(...) / RadarPath_PlanAll(...) ->
 *      Chassis_GoTo_Pos(start, goal, yaw_rad, delay_ms)
 */

#ifndef PATH_PLANNING_H
#define PATH_PLANNING_H

#include <stdbool.h>
#include <stdint.h>
#include "struct_typedef.h"
#include "radar_client.h"

/* ============================== 可调参数 ============================== */

#define RADAR_PATH_GRID_COUNT            25U
#define RADAR_PATH_PRESET_MAX            32U

/* 拐角原地旋转后的稳态等待延时（ms），便于车体消振后再走下一段直线。 */
#define RADAR_PATH_TURN_SETTLE_MS        80U
/* 小于该角度差（rad，约3°）时认为方向一致，跳过拐角原地旋转。 */
#define RADAR_PATH_YAW_TURN_THRESHOLD    0.05f
/* 航向零位偏置：默认 0 rad(QIANMIAN) 朝场地 Y+(上)，+PI/2 朝 X-(左)，-PI/2 朝 X+(右)。 */
#define RADAR_PATH_HEADING_ZERO_OFFSET   1.57079632679f

/* 1=预设表未命中时自动现场执行一次本地 5x5 A* 补规划；0=仅允许查预设表。 */
#define RADAR_PATH_ENABLE_ON_DEMAND_PLAN 1U

/*
 * 1=规划前必须先获得有效障碍方格图（来自 GridScan / EnsureGridValid / SetLocalObstacles），
 *    未获取时拒绝规划以免盲跑撞障（推荐）；
 * 0=未获取到雷达方格时允许按当前本地障碍掩码（默认空场）规划。
 */
#define RADAR_PATH_REQUIRE_VALID_GRID    1U

/*
 * 永久屏蔽方格掩码（对应上位机黄色屏蔽方格，bit0~bit24 对应格 0~24）。
 * 默认永久屏蔽 6、8、16、18 号方格；本地 5x5 A* 规划会自动与动态扫描障碍合并。
 */
#define RADAR_PATH_STATIC_BLOCKED_MASK \
    ((1UL << 6U) | (1UL << 8U) | (1UL << 16U) | (1UL << 18U))

/* 本地 5x5 A* 代价参数：在步数最短的前提下优先少拐弯、远离障碍邻格。 */
#define RADAR_PATH_ASTAR_STEP_COST       100U
#define RADAR_PATH_ASTAR_TURN_COST       25U
#define RADAR_PATH_ASTAR_PROXIMITY_COST  4U

/* 默认超时时间（ms），各接口传入 0 时自动使用对应默认值。 */
#define RADAR_PATH_SELECT_TIMEOUT_MS     5000U
#define RADAR_PATH_CALIBRATE_TIMEOUT_MS  10000U
#define RADAR_PATH_GRID_SCAN_TIMEOUT_MS  10000U
#define RADAR_PATH_SCAN_ONCE_TIMEOUT_MS  10000U
#define RADAR_PATH_READ_STATE_TIMEOUT_MS 2000U
#define RADAR_PATH_PLAN_TIMEOUT_MS       1500U
#define RADAR_PATH_STOP_TIMEOUT_MS       2500U

/* ============================== 类型定义 ============================== */

/* 拐角旋转策略可调开关 */
typedef enum {
    RADAR_TURN_ALIGN_EVERY_SEGMENT = 0, /* 含第1段在内：每段先原地转到行驶方向，再直行 */
    RADAR_TURN_AFTER_FIRST_SEGMENT,     /* 第1段保持出发朝向先直行到第1个拐点，到拐点后再原地转 */
    RADAR_TURN_GOAL_ONLY,               /* 全程保持出发朝向平移走折线，仅到终点后再转至目标yaw */
    RADAR_TURN_FRONT_BACK               /* 每段先原地对齐到“车头或车尾朝行进方向”（取转角小者），只前进/倒车不横移；末段与目标yaw平行时直接取该朝向 */
} RadarPathTurnMode_t;

#define RADAR_PATH_DEFAULT_TURN_MODE     RADAR_TURN_AFTER_FIRST_SEGMENT

typedef enum {
    RADAR_PATH_OK = 0,
    RADAR_PATH_ERR_NOT_INIT,
    RADAR_PATH_ERR_INVALID_PARAM,
    RADAR_PATH_ERR_MUTEX,
    RADAR_PATH_ERR_NOT_CONNECTED,
    RADAR_PATH_ERR_ZONE_NOT_CONFIRMED,
    RADAR_PATH_ERR_NO_SAVED_GRID,
    RADAR_PATH_ERR_BUSY,
    RADAR_PATH_ERR_REJECTED,
    RADAR_PATH_ERR_CANCELED,
    RADAR_PATH_ERR_STOP_FAILED,
    RADAR_PATH_ERR_DELIVERY_FAILED,
    RADAR_PATH_ERR_RADAR_ERROR,
    RADAR_PATH_ERR_PLAN_STATUS,
    RADAR_PATH_ERR_TIMEOUT,
    RADAR_PATH_ERR_ROUTE_NOT_FOUND
} RadarPathStatus_t;

typedef struct {
    fp32 x_m;
    fp32 y_m;
} RadarGridCoord_t;

typedef struct {
    uint8_t start_grid;
    uint8_t goal_grid;
} RadarRoutePair_t;

typedef struct {
    uint8_t start_grid;
    uint8_t goal_grid;
    uint8_t waypoint_count;
    uint8_t waypoints[RADAR_CLIENT_MAX_WAYPOINTS];
    uint8_t plan_status;
    bool valid;
} RadarPresetRoute_t;

/* ============================== 初始化与配置 ============================== */

extern bool RadarPath_Init(void);
extern void RadarPath_SetTurnMode(RadarPathTurnMode_t mode);
extern RadarPathTurnMode_t RadarPath_GetTurnMode(void);
extern bool RadarPath_GetGridCoord(uint8_t grid_id, fp32 *out_x_m, fp32 *out_y_m);

/* ============================== 状态查询 ============================== */

extern bool RadarPath_IsConnected(void);
extern bool RadarPath_IsZoneConfirmed(uint8_t *out_zone);
extern bool RadarPath_GetLastError(radar_client_error_t *out_err);
extern bool RadarPath_GetLastPlanStatus(uint8_t *out_path_status);

/* ============================== 雷达业务接口 ============================== */

extern RadarPathStatus_t RadarPath_SelectZone(uint8_t zone, uint32_t timeout_ms);
extern RadarPathStatus_t RadarPath_Calibrate(uint32_t timeout_ms,
                                             radar_client_calibration_t *out_cal);
extern RadarPathStatus_t RadarPath_GridScan(uint32_t timeout_ms,
                                            radar_client_grid_result_t *out_grid);
extern RadarPathStatus_t RadarPath_ScanOnce(uint32_t timeout_ms,
                                            radar_client_obstacle_result_t *out_obstacles);
extern RadarPathStatus_t RadarPath_EnsureGridValid(uint32_t timeout_ms,
                                                   radar_client_persisted_state_t *out_persisted);

extern RadarPathStatus_t RadarPath_PlanSingle(uint8_t start_grid,
                                              uint8_t goal_grid,
                                              RadarPresetRoute_t *out_route,
                                              uint32_t timeout_ms);
extern RadarPathStatus_t RadarPath_PlanAll(RadarPresetRoute_t *routes,
                                           uint8_t count,
                                           uint32_t per_segment_timeout_ms,
                                           uint8_t *out_failed_index);

extern RadarPathStatus_t RadarPath_ConfigurePresetRoutes(const RadarRoutePair_t *pairs,
                                                         uint8_t count);
extern RadarPathStatus_t RadarPath_PlanPresetRoutes(uint32_t per_segment_timeout_ms,
                                                    uint8_t *out_failed_index);
extern const RadarPresetRoute_t *RadarPath_GetPresetRoutes(uint8_t *out_count);
extern RadarPathStatus_t RadarPath_Stop(uint32_t timeout_ms);

/* ============================== 本地障碍图接口 ============================== */

extern RadarPathStatus_t RadarPath_SetLocalObstacles(const uint8_t *grid_ids, uint8_t count);
extern RadarPathStatus_t RadarPath_SetObstacleMask(uint32_t obstacle_mask);
extern uint32_t RadarPath_GetObstacleMask(void);
extern RadarPathStatus_t RadarPath_SetStaticBlockedMask(uint32_t blocked_mask);
extern uint32_t RadarPath_GetStaticBlockedMask(void);
extern uint32_t RadarPath_GetEffectiveObstacleMask(void);
extern bool RadarPath_HasLocalGrid(void);

/* ============================== 底盘移动接口 ============================== */

extern RadarPathStatus_t Chassis_GoTo_Pos(uint8_t start_grid,
                                          uint8_t goal_grid,
                                          fp32 yaw_rad,
                                          uint16_t delay_ms);

#endif /* PATH_PLANNING_H */

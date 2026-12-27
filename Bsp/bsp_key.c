#include "main.h"
#include "bsp_key.h"

typedef struct {
    GPIO_TypeDef  *port;
    uint16_t       pin;
    GPIO_PinState  active_level;
} KeyConfig_t;

typedef enum {
    KEY_STATE_IDLE = 0,
    KEY_STATE_DEBOUNCE_PRESS,
    KEY_STATE_PRESSED,
    KEY_STATE_DEBOUNCE_RELEASE,
    KEY_STATE_WAIT_DOUBLE,
    KEY_STATE_LONG_WAIT_RELEASE
} KeyState_t;

typedef struct {
    KeyState_t state;
    uint8_t    is_pressed;
    uint8_t    click_count;
    KeyEvent_t event;
    uint16_t   debounce_ms;
    uint16_t   timer_ms;
} KeyContext_t;

/* 按键硬件映射表：与 KeyId_t 顺序一一对应，拓展新按键只需在此添加一行 */
static const KeyConfig_t s_key_cfg[KEY_ID_MAX] = {
    [KEY_ID_1] = { Key1_GPIO_Port, Key1_Pin, GPIO_PIN_RESET },
    [KEY_ID_2] = { Key2_GPIO_Port, Key2_Pin, GPIO_PIN_RESET },
    [KEY_ID_3] = { key3_GPIO_Port, key3_Pin, GPIO_PIN_RESET },
    [KEY_ID_4] = { Key4_GPIO_Port, Key4_Pin, GPIO_PIN_RESET },
};

static KeyContext_t s_key_ctx[KEY_ID_MAX];

static uint8_t key_read_raw(KeyId_t id) {
    const KeyConfig_t *cfg = &s_key_cfg[id];
    return (HAL_GPIO_ReadPin(cfg->port, cfg->pin) == cfg->active_level) ? 1U : 0U;
}

static void key_update_one(KeyId_t id) {
    KeyContext_t *ctx = &s_key_ctx[id];
    uint8_t raw_pressed = key_read_raw(id);

    switch (ctx->state) {
    case KEY_STATE_IDLE:
        if (raw_pressed) {
            ctx->debounce_ms = 0U;
            ctx->state = KEY_STATE_DEBOUNCE_PRESS;
        }
        break;

    case KEY_STATE_DEBOUNCE_PRESS:
        if (ctx->click_count > 0U) {
            ctx->timer_ms += KEY_SCAN_INTERVAL_MS;
        }
        if (raw_pressed) {
            ctx->debounce_ms += KEY_SCAN_INTERVAL_MS;
            if (ctx->debounce_ms >= KEY_DEBOUNCE_TIME_MS) {
                ctx->is_pressed = 1U;
                ctx->debounce_ms = 0U;
                ctx->timer_ms = 0U;
                ctx->state = KEY_STATE_PRESSED;
            }
        } else {
            ctx->debounce_ms = 0U;
            ctx->state = (ctx->click_count > 0U) ? KEY_STATE_WAIT_DOUBLE : KEY_STATE_IDLE;
        }
        break;

    case KEY_STATE_PRESSED:
        if (raw_pressed) {
            ctx->debounce_ms = 0U;
            ctx->timer_ms += KEY_SCAN_INTERVAL_MS;
            if (ctx->timer_ms >= KEY_LONG_PRESS_MS) {
                ctx->event = KEY_EVENT_LONG_PRESS;
                ctx->click_count = 0U;
                ctx->timer_ms = 0U;
                ctx->debounce_ms = 0U;
                ctx->state = KEY_STATE_LONG_WAIT_RELEASE;
            }
        } else {
            ctx->debounce_ms = 0U;
            ctx->state = KEY_STATE_DEBOUNCE_RELEASE;
        }
        break;

    case KEY_STATE_DEBOUNCE_RELEASE:
        if (raw_pressed) {
            ctx->debounce_ms = 0U;
            ctx->timer_ms += KEY_SCAN_INTERVAL_MS;
            ctx->state = KEY_STATE_PRESSED;
        } else {
            ctx->debounce_ms += KEY_SCAN_INTERVAL_MS;
            if (ctx->debounce_ms >= KEY_DEBOUNCE_TIME_MS) {
                ctx->is_pressed = 0U;
                ctx->debounce_ms = 0U;
                ctx->timer_ms = 0U;
                if (ctx->click_count == 0U) {
                    ctx->click_count = 1U;
                    ctx->state = KEY_STATE_WAIT_DOUBLE;
                } else {
                    ctx->event = KEY_EVENT_DOUBLE_CLICK;
                    ctx->click_count = 0U;
                    ctx->state = KEY_STATE_IDLE;
                }
            }
        }
        break;

    case KEY_STATE_WAIT_DOUBLE:
        ctx->timer_ms += KEY_SCAN_INTERVAL_MS;
        if (raw_pressed) {
            ctx->debounce_ms = 0U;
            ctx->state = KEY_STATE_DEBOUNCE_PRESS;
        } else if (ctx->timer_ms >= KEY_DOUBLE_CLICK_MS) {
            ctx->event = KEY_EVENT_SINGLE_CLICK;
            ctx->click_count = 0U;
            ctx->timer_ms = 0U;
            ctx->state = KEY_STATE_IDLE;
        }
        break;

    case KEY_STATE_LONG_WAIT_RELEASE:
        if (!raw_pressed) {
            ctx->debounce_ms += KEY_SCAN_INTERVAL_MS;
            if (ctx->debounce_ms >= KEY_DEBOUNCE_TIME_MS) {
                ctx->is_pressed = 0U;
                ctx->debounce_ms = 0U;
                ctx->timer_ms = 0U;
                ctx->state = KEY_STATE_IDLE;
            }
        } else {
            ctx->debounce_ms = 0U;
        }
        break;

    default:
        ctx->state = KEY_STATE_IDLE;
        ctx->is_pressed = 0U;
        ctx->click_count = 0U;
        ctx->debounce_ms = 0U;
        ctx->timer_ms = 0U;
        break;
    }
}

void bsp_key_scan(void) {
    for (uint8_t i = 0U; i < (uint8_t)KEY_ID_MAX; i++) {
        key_update_one((KeyId_t)i);
    }
}

KeyEvent_t bsp_key_get_event(KeyId_t id) {
    if ((uint8_t)id >= (uint8_t)KEY_ID_MAX) {
        return KEY_EVENT_NONE;
    }
    KeyEvent_t evt = s_key_ctx[id].event;
    s_key_ctx[id].event = KEY_EVENT_NONE;
    return evt;
}

uint8_t bsp_key_is_pressed(KeyId_t id) {
    if ((uint8_t)id >= (uint8_t)KEY_ID_MAX) {
        return 0U;
    }
    return s_key_ctx[id].is_pressed;
}

void bsp_key_reset(void) {
    for (uint8_t i = 0U; i < (uint8_t)KEY_ID_MAX; i++) {
        s_key_ctx[i].state = KEY_STATE_IDLE;
        s_key_ctx[i].is_pressed = 0U;
        s_key_ctx[i].click_count = 0U;
        s_key_ctx[i].event = KEY_EVENT_NONE;
        s_key_ctx[i].debounce_ms = 0U;
        s_key_ctx[i].timer_ms = 0U;
    }
}

/* 兼容旧接口：内部按 KEY_SCAN_INTERVAL_MS 推进 KEY1 状态机，避免与 bsp_key_scan() 同时调用 */
uint8_t isKeyClicked(void) {
    key_update_one(KEY_ID_1);
    return (bsp_key_get_event(KEY_ID_1) == KEY_EVENT_SINGLE_CLICK) ? 1U : 0U;
}
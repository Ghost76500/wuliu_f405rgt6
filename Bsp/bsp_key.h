#ifndef BSP_KEY_H
#define BSP_KEY_H

#include <stdint.h>

/* 按键扫描周期与时间阈值 (ms) */
#define KEY_SCAN_INTERVAL_MS   10U   // 按键任务调用 bsp_key_scan() 的周期
#define KEY_DEBOUNCE_TIME_MS   30U   // 消抖时间
#define KEY_DOUBLE_CLICK_MS    300U  // 两次单击之间的最大间隔
#define KEY_LONG_PRESS_MS      800U  // 长按触发时间

/* 按键 ID：后续拓展按键只需在此追加，并在 bsp_key.c 的 s_key_cfg 中增加对应配置 */
typedef enum {
    KEY_ID_1 = 0,
    KEY_ID_2,
    KEY_ID_3,
    KEY_ID_4,
    KEY_ID_MAX
} KeyId_t;

/* 按键事件 */
typedef enum {
    KEY_EVENT_NONE = 0,
    KEY_EVENT_SINGLE_CLICK,
    KEY_EVENT_DOUBLE_CLICK,
    KEY_EVENT_LONG_PRESS
} KeyEvent_t;

/* 兼容旧消息枚举 */
typedef enum {
    KEY_NONE = 0,     // 没有按键
    KEY1_PRESSED_MSG  // 按键1被按下
} KeyMessage_t;

void bsp_key_scan(void);
KeyEvent_t bsp_key_get_event(KeyId_t id);
uint8_t bsp_key_is_pressed(KeyId_t id);
void bsp_key_reset(void);

extern uint8_t isKeyClicked(void);

#endif /* BSP_KEY_H */
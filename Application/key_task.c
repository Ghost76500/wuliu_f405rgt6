#include "bsp_key.h"
#include "cmsis_os2.h"
#include "bsp_led.h"
#include "bsp_servo_pwm.h"
#include "CAN_receive.h"
#include "X_V2.h"
#include "zdt_motor.h"
#include "tower.h"
#include "position_task.h"

extern osMessageQueueId_t KeyQueueHandle;

static void shengjiang(int32_t start_position, int32_t target_position, uint16_t times);

void key_task(void *argument) {

    for (;;) {
        bsp_key_scan();

        for (uint8_t i = 0U; i < (uint8_t)KEY_ID_MAX; i++) {
            KeyEvent_t evt = bsp_key_get_event((KeyId_t)i);
            if (evt == KEY_EVENT_NONE) {
                continue;
            }

            switch ((KeyId_t)i) {
            case KEY_ID_1:
                if (evt == KEY_EVENT_SINGLE_CLICK) {
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_DOUBLE_CLICK) {
                    /* KEY1 双击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_LONG_PRESS) {
                    /* KEY1 长按处理 */
                    bsp_led_toggle(CORE_ONE);
                }
                break;

            case KEY_ID_2:
                if (evt == KEY_EVENT_SINGLE_CLICK) {
                    /* KEY2 单击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_DOUBLE_CLICK) {
                    /* KEY2 双击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_LONG_PRESS) {
                    /* KEY2 长按处理 */
                    bsp_led_toggle(CORE_ONE);
                }
                break;

            case KEY_ID_3:
                if (evt == KEY_EVENT_SINGLE_CLICK) {
                    /* KEY3 单击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_DOUBLE_CLICK) {
                    /* KEY3 双击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_LONG_PRESS) {
                    /* KEY3 长按处理 */
                    bsp_led_toggle(CORE_ONE);
                }
                break;

            case KEY_ID_4:
                if (evt == KEY_EVENT_SINGLE_CLICK) {
                    /* KEY4 单击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_DOUBLE_CLICK) {
                    /* KEY4 双击处理 */
                    bsp_led_toggle(CORE_ONE);
                } else if (evt == KEY_EVENT_LONG_PRESS) {
                    /* KEY4 长按处理 */
                    bsp_led_toggle(CORE_ONE);
                }
                break;

            default:
                break;
            }
        }

        osDelay(KEY_SCAN_INTERVAL_MS);
    }
}
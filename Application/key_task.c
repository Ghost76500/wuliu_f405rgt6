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
        if (isKeyClicked() == 1) 
        {
            bsp_led_toggle(CORE_ONE);
            osDelay(200); 
            //Update_OPS(-1.960, 1.049, HOUMIAN);
            //shengjiang(0, 10000, 1);
            /*
            Motor_35_MoveTo(2000);
            osDelay(1000);
            Motor_35_MoveTo(5000);
            osDelay(1000);
            Motor_35_MoveTo(10000);
            osDelay(1000);
            Motor_35_MoveTo(0);*/
        }
        osDelay(10); // 延时10毫秒
  }
}

void jiaqu_test(void){
    grab_materials_ground(50, 1); // 绿色，放到一号位
}

/*
 * @brief 丝杆电机上下升降往复循环
 * @param start_position  起始绝对位置（脉冲数，正值向下，负值向上）
 * @param target_position 目标绝对位置（脉冲数，正值向下，负值向上）
 * @param times           往复循环次数（1次表示：起始位置 -> 目标位置 -> 回到起始位置）
 * @retval void
 */
static void shengjiang(int32_t start_position, int32_t target_position, uint16_t times)
{
    int64_t diff;
    uint32_t move_delay_ms;

    if (times == 0U)
    {
        return;
    }

    diff = (int64_t)target_position - (int64_t)start_position;
    if (diff < 0)
    {
        diff = -diff;
    }

    /* 3000 RPM 无加减速下按行程估算单程到位延时（保底 200ms，避免指令粘包或未到位换向） */
    move_delay_ms = (uint32_t)(diff / 60) + 200U;

    Motor_35_MoveTo(start_position);
    osDelay(500);

    for (uint16_t i = 0; i < times; i++)
    {
        Motor_35_MoveTo(target_position);
        osDelay(move_delay_ms);

        Motor_35_MoveTo(start_position);
        osDelay(move_delay_ms);
    }
}
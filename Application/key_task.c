#include "bsp_key.h"
#include "cmsis_os2.h"
#include "bsp_led.h"
#include "bsp_servo_pwm.h"
#include "CAN_receive.h"
#include "X_V2.h"
#include "zdt_motor.h"
#include "tower.h"

extern osMessageQueueId_t KeyQueueHandle;

void key_task(void *argument) {

    for (;;) {
        if (isKeyClicked() == 1) 
        {
            bsp_led_toggle(CORE_ONE);
            osDelay(200); 
            
            
        }
        osDelay(10); // 延时10毫秒
  }
}

void jiaqu_test(void){
    grab_materials_ground(50, 1); // 绿色，放到一号位
}
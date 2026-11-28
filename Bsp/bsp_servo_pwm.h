#ifndef __BSP_SERVO_PWM_H
#define __BSP_SERVO_PWM_H

#include "stdint.h"


extern void bsp_servo_pwm_init(void); // 初始化所有舵机 PWM
extern void bsp_gimbal_angle_set(uint16_t duty); // 设置云台舵机角度
extern void bsp_gripper_state_set(uint16_t duty); // 设置夹爪舵机状态
extern void bsp_turntable_angle_set(uint16_t duty); // 设置转盘舵机角度
extern void bsp_radar_angle_set(uint16_t duty); // 设置雷达舵机角度
extern void gimbal_turn(uint16_t num, uint16_t step_delay_ms); // 云台转动函数

#endif /* __BSP_SERVO_PWM_H */

#ifndef __OLED_UI_DRIVER_H
#define __OLED_UI_DRIVER_H
#include "stm32f4xx_hal.h"
#include "stm32f4xx.h"
#include "main.h"
#include "OLED_UI/misc.h"

/* 按键映射：
 *   Key1 (PC2): 不参与菜单交互
 *   Key2 (PA8): 单击确认/进入，长按(800ms)返回上一级
 *   key3 (PC8): 下一项
 *   Key4 (PC9): 上一项
 */
#define OLED_UI_KEY2_LONG_PRESS_MS   (800U)

uint8_t OLED_UI_Key2_GetEnter(void);
uint8_t OLED_UI_Key2_GetBack(void);

#define Key_GetEnterStatus()    OLED_UI_Key2_GetEnter()
#define Key_GetBackStatus()     OLED_UI_Key2_GetBack()
#define Key_GetUpStatus()       HAL_GPIO_ReadPin(Key4_GPIO_Port, Key4_Pin)
#define Key_GetDownStatus()     HAL_GPIO_ReadPin(key3_GPIO_Port, key3_Pin)

void Timer_Init(void);
void Key_Init(void);

void Encoder_Init(void);
void Encoder_Enable(void);
void Encoder_Disable(void);
int16_t Encoder_Get(void);

void Delay_ms(uint32_t xms);
void Delay_s(uint32_t xs);

#endif

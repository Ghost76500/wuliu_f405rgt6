#ifndef __OLED_DRIVER_H
#define __OLED_DRIVER_H

#include "stm32f4xx.h"
#include "stm32f4xx_hal.h"
#include <string.h>
#include <math.h>
#include <stdbool.h>
#include <stdarg.h>
#include <stdio.h>
#include "main.h"

#define SSD1306
#define OLED_I2C_ADDR        (0x78)
#define OLED_FLIP_VERTICAL   (1)

#define OLED_CMD             0
#define OLED_DATA            1

void OLED_Init(void);
void OLED_Update(void);
void OLED_UpdateArea(uint8_t X, uint8_t Y, uint8_t Width, uint8_t Height);
void OLED_SetColorMode(bool colormode);
void OLED_Brightness(int16_t Brightness);

#endif

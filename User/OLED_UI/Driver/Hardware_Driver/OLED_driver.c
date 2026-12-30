#include "stm32f4xx_hal.h"
#include "OLED_driver.h"
#include "i2c.h"
#include "cmsis_os2.h"

uint8_t OLED_DisplayBuf[64 / 8][128];
static bool OLED_ColorMode = true;

static void OLED_WaitI2CReady(void)
{
    uint32_t start = HAL_GetTick();
    while (hi2c1.State != HAL_I2C_STATE_READY)
    {
        if (osKernelGetState() == osKernelRunning)
        {
            osDelay(1);
        }
        if ((HAL_GetTick() - start) > 100U)
        {
            break;
        }
    }
}

static void OLED_Write_CMD(uint8_t cmd)
{
    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x00, I2C_MEMADD_SIZE_8BIT, &cmd, 1, 100);
}

static void OLED_WriteDataArr(uint8_t *Data, uint16_t Count)
{
    if (Count == 0U)
    {
        return;
    }
    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x40, I2C_MEMADD_SIZE_8BIT, Data, Count, 100);
}

static void OLED_SetCursor(uint8_t Page, uint8_t X)
{
#ifdef SH1106
    X = (uint8_t)(X + 2U);
#endif
    uint8_t cmds[3] = {
        (uint8_t)(0xB0U | Page),
        (uint8_t)(0x10U | ((X & 0xF0U) >> 4)),
        (uint8_t)(0x00U | (X & 0x0FU))
    };
    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x00, I2C_MEMADD_SIZE_8BIT, cmds, sizeof(cmds), 100);
}

void OLED_Init(void)
{
    static const uint8_t init_cmd[] = {
        0xAE,       /* Display OFF */
        0xD5, 0x80, /* Display clock divide */
        0xA8, 0x3F, /* Multiplex ratio: 1/64 */
        0xD3, 0x00, /* Display offset */
        0x40,       /* Start line */
        OLED_FLIP_VERTICAL ? 0xA0 : 0xA1,
        OLED_FLIP_VERTICAL ? 0xC0 : 0xC8,
        0xDA, 0x12, /* COM pins hardware config */
        0x81, 0xCF, /* Contrast */
        0xD9, 0xF1, /* Pre-charge period */
        0xDB, 0x30, /* VCOMH deselect level */
        0xA4,       /* Entire display ON resume */
        0xA6,       /* Normal display */
        0x8D, 0x14, /* Charge pump ON */
        0x20, 0x00, /* Horizontal addressing mode */
        0xAF        /* Display ON */
    };

    if (osKernelGetState() == osKernelRunning)
    {
        osDelay(20);
    }
    else
    {
        HAL_Delay(20);
    }

    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x00, I2C_MEMADD_SIZE_8BIT, (uint8_t *)init_cmd, sizeof(init_cmd), 200);
    memset(OLED_DisplayBuf, 0x00, sizeof(OLED_DisplayBuf));
    OLED_Update();
}

void OLED_Update(void)
{
    uint8_t addr_cmds[] = {
        0x21, 0x00, 0x7F, /* Column range 0..127 */
        0x22, 0x00, 0x07  /* Page range 0..7 */
    };

    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x00, I2C_MEMADD_SIZE_8BIT, addr_cmds, sizeof(addr_cmds), 100);
    HAL_I2C_Mem_Write_DMA(&hi2c1, OLED_I2C_ADDR, 0x40, I2C_MEMADD_SIZE_8BIT, OLED_DisplayBuf[0], sizeof(OLED_DisplayBuf));
    OLED_WaitI2CReady();
}

void OLED_UpdateArea(uint8_t X, uint8_t Y, uint8_t Width, uint8_t Height)
{
    if (X >= 128U || Y >= 64U || Width == 0U || Height == 0U)
    {
        return;
    }

    if ((uint16_t)X + Width > 128U)
    {
        Width = (uint8_t)(128U - X);
    }
    if ((uint16_t)Y + Height > 64U)
    {
        Height = (uint8_t)(64U - Y);
    }

    uint8_t start_page = (uint8_t)(Y / 8U);
    uint8_t end_page = (uint8_t)((Y + Height - 1U) / 8U);

    for (uint8_t page = start_page; page <= end_page && page < 8U; page++)
    {
        OLED_SetCursor(page, X);
        OLED_WriteDataArr(&OLED_DisplayBuf[page][X], Width);
    }
}

void OLED_SetColorMode(bool colormode)
{
    OLED_ColorMode = colormode;
    OLED_Write_CMD(OLED_ColorMode ? 0xA6 : 0xA7);
}

void OLED_Brightness(int16_t Brightness)
{
    if (Brightness < 0)
    {
        Brightness = 0;
    }
    else if (Brightness > 255)
    {
        Brightness = 255;
    }
    uint8_t cmds[2] = {0x81, (uint8_t)Brightness};
    OLED_WaitI2CReady();
    HAL_I2C_Mem_Write(&hi2c1, OLED_I2C_ADDR, 0x00, I2C_MEMADD_SIZE_8BIT, cmds, sizeof(cmds), 100);
}

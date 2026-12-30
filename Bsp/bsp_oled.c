#include "bsp_oled.h"

void oled_init(void)
{
    OLED_Init();
    OLED_Clear();
    OLED_Update();
}

void oled_show(uint8_t *code_data)
{
    /* OLED 显存与 I2C1 由 output_task 的 OLED_UI 独占管理，避免多任务并发冲突 */
    (void)code_data;
}
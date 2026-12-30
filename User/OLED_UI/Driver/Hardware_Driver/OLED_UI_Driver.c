#include "OLED_UI_Driver.h"
#include "cmsis_os2.h"

/* Key2 单击/长按状态机：
 * OLED_UI 在按键状态从 0->1 时触发 Enter / Back。
 * 因此仅在判定出短按松开或达到长按阈值时，向对应通道输出 1 个周期的 0 后恢复为 1。
 */
static uint8_t s_key2_pressed = 0U;
static uint8_t s_key2_long_triggered = 0U;
static uint32_t s_key2_press_tick = 0U;
static uint8_t s_enter_pulse = 0U;
static uint8_t s_back_pulse = 0U;

static void OLED_UI_Key2_Update(void)
{
    uint8_t raw_pressed = (HAL_GPIO_ReadPin(Key2_GPIO_Port, Key2_Pin) == GPIO_PIN_RESET) ? 1U : 0U;
    uint32_t now = HAL_GetTick();

    if (raw_pressed)
    {
        if (!s_key2_pressed)
        {
            s_key2_pressed = 1U;
            s_key2_long_triggered = 0U;
            s_key2_press_tick = now;
        }
        else if (!s_key2_long_triggered && ((now - s_key2_press_tick) >= OLED_UI_KEY2_LONG_PRESS_MS))
        {
            s_key2_long_triggered = 1U;
            s_back_pulse = 1U;
        }
    }
    else
    {
        if (s_key2_pressed)
        {
            if (!s_key2_long_triggered)
            {
                s_enter_pulse = 1U;
            }
            s_key2_pressed = 0U;
            s_key2_long_triggered = 0U;
        }
    }
}

uint8_t OLED_UI_Key2_GetEnter(void)
{
    OLED_UI_Key2_Update();
    if (s_enter_pulse)
    {
        s_enter_pulse = 0U;
        return 0U;
    }
    return 1U;
}

uint8_t OLED_UI_Key2_GetBack(void)
{
    if (s_back_pulse)
    {
        s_back_pulse = 0U;
        return 0U;
    }
    return 1U;
}

void Timer_Init(void)
{
}

void Key_Init(void)
{
}

void Encoder_Init(void)
{
}

void Encoder_Enable(void)
{
}

void Encoder_Disable(void)
{
}

int16_t Encoder_Get(void)
{
    return 0;
}

void Delay_ms(uint32_t xms)
{
    if (osKernelGetState() == osKernelRunning)
    {
        osDelay(xms);
    }
    else
    {
        HAL_Delay(xms);
    }
}

void Delay_s(uint32_t xs)
{
    while (xs--)
    {
        Delay_ms(1000);
    }
}

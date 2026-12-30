# OLED_UI 菜单控制使用手册（人机双用版）

> 适用工程：`wuliu_f405rgt6`（STM32F405RGT6 + FreeRTOS + CMake + `gcc-arm-none-eabi`）  
> 来源框架：`bdth-7777777/OLED_UI`（HAL F4 移植版，已适配 I2C1 DMA、UTF-8、FreeRTOS、4 按键定制）  
> 本文档同时面向 **开发者（用户）** 与 **后续 AI Agent**，记录当前真实代码状态、操作方式、扩展规范与踩坑约束。

---

## 目录

1. [快速总览与按键操作（面向用户）](#1-快速总览与按键操作面向用户)
2. [当前菜单结构](#2-当前菜单结构)
3. [目录与关键文件地图（面向 AI Agent）](#3-目录与关键文件地图面向-ai-agent)
4. [硬件与运行架构约束](#4-硬件与运行架构约束)
5. [修改与新增菜单标准流程](#5-修改与新增菜单标准流程)
6. [添加自定义图标（32×32 磁贴）](#6-添加自定义图标3232-磁贴)
7. [动画速度、手感与交互参数调优](#7-动画速度手感与交互参数调优)
8. [自定义状态页 / 实时监控页开发规范](#8-自定义状态页--实时监控页开发规范)
9. [已修复问题与已知风险（AI Agent 必读）](#9-已修复问题与已知风险ai-agent-必读)
10. [构建与验证规范](#10-构建与验证规范)

---

## 1. 快速总览与按键操作（面向用户）

设备上电后先播放开机动画（`output_boot_animation()`，25 帧 × 80ms，约 2s），随后自动进入 `OLED_UI` 主菜单 `MainMenuPage`。

### 当前按键映射

全部按键均为 **低电平有效**（`GPIO_PIN_RESET` 表示按下，松开为 `GPIO_PIN_SET`）。

| 按键宏名（注意大小写） | MCU 引脚 | 菜单功能 | 说明 |
| :--- | :--- | :--- | :--- |
| `Key1_GPIO_Port` / `Key1_Pin` | `PC2` | **不参与菜单交互** | 保留给业务/其他逻辑 |
| `Key2_GPIO_Port` / `Key2_Pin` | `PA8` | **单击**：确认 / 进入<br>**长按（800ms）**：返回上一级 | 通过 `OLED_UI_Key2_Update()` 状态机复用，长按松开不会误触发单击 |
| `key3_GPIO_Port` / `key3_Pin` | `PC8` | **下一项** | 注意宏名中 `key3` 为**小写 `k`** |
| `Key4_GPIO_Port` / `Key4_Pin` | `PC9` | **上一项** | 支持长按连翻 |

### 按键复用原理（`OLED_UI_Driver.c`）

`OLED_UI` 内部在按键状态从 `0 -> 1` 跳变时触发 `Enter` 或 `Back` 事件。因此：
- `Key2` 短按并在 `800ms` 前松开 → 在 `Key_GetEnterStatus()` 中输出 1 个周期的 `0`，下一周期恢复为 `1`，触发 **确认/进入**。
- `Key2` 按住满 `OLED_UI_KEY2_LONG_PRESS_MS`（当前 `800U` ms） → 在 `Key_GetBackStatus()` 中输出 1 个周期的 `0`，下一周期恢复为 `1`，触发 **返回上一级**，且标记 `s_key2_long_triggered = 1`，松开时不再触发 `Enter`。

修改长按阈值：编辑 `User/OLED_UI/Driver/Hardware_Driver/OLED_UI_Driver.h` 中的：
```c
#define OLED_UI_KEY2_LONG_PRESS_MS   (800U)
```

---

## 2. 当前菜单结构

开机默认进入 `MainMenuPage`（磁贴菜单 `MENU_TYPE_TILES`）：

```text
MainMenuPage (磁贴菜单, UNLINEAR, SPEED=12)
├── [1] Monitor   (Image_car 图标)  -> MonitorMenuPage (MENU_TYPE_EMPTY)
│                                      实时调用 output_draw_status_page() 显示：
│                                      ODOM 模式/到位、X/Y、Yaw、CX/CY、Wz、
│                                      TASK(color_task)、EX/EY、TYaw
├── [2] Settings  (Image_setings)   -> SettingsMenuPage (列表菜单)
│   ├── 亮度       (IntBox + 进度条窗口, 5~255)
│   ├── 黑暗模式   (BoolRadioBox: ColorMode)
│   ├── 显示帧率   (BoolRadioBox: OLED_UI_ShowFps)
│   ├── 此设备     -> AboutThisDeviceMenuPage
│   ├── 关于OLED UI -> AboutOLED_UIMenuPage
│   ├── 长文本测试项
│   └── [返回]     -> OLED_UI_Back()
├── [3] Cube      (Image_cube / Gif_cube) -> DrawMenuPage
└── [4] More      (Image_more)      -> MoreMenuPage
```

---

## 3. 目录与关键文件地图（面向 AI Agent）

所有路径均相对于仓库根目录 `E:\STM32VSCode\wuliu_f405rgt6`：

| 文件路径 | 职责 | 是否常改 |
| :--- | :--- | :--- |
| `User/OLED_UI/OLED_UI/OLED_UI_MenuData.c` | 所有 `MenuItem[]`、`MenuPage`、`MenuWindow`、`SPEED` 宏定义 | **高频修改** |
| `User/OLED_UI/OLED_UI/OLED_UI_MenuData.h` | 所有菜单项数组与页面结构体的 `extern` 声明 | **高频修改** |
| `User/OLED_UI/OLED_UI/OLED_UI.h` | 用户可配置宏（滚动速度、长按间隔、淡出时长、前缀符号）及全部结构体/API 声明 | 中频 |
| `User/OLED_UI/OLED_UI/OLED_UI.c` | 框架核心状态机、动画插值（`ChangeFloatNum`）、按键采样、渐隐转场（`RunFadeOut`） | 仅修 bug 时改 |
| `User/OLED_UI/Driver/Hardware_Driver/OLED_UI_Driver.h` | 4 按键读取宏、`OLED_UI_KEY2_LONG_PRESS_MS`、编码器/延时接口声明 | 改按键时改 |
| `User/OLED_UI/Driver/Hardware_Driver/OLED_UI_Driver.c` | `Key2` 单击/长按状态机、编码器空实现、`Delay_ms`（FreeRTOS 下走 `osDelay`） | 改按键时改 |
| `User/OLED_UI/Driver/Hardware_Driver/OLED_driver.h` | I2C 地址 `0x78`、屏幕翻转 `OLED_FLIP_VERTICAL`、硬件驱动接口声明 | 低频 |
| `User/OLED_UI/Driver/Hardware_Driver/OLED_driver.c` | `hi2c1` 400kHz + DMA 整帧刷新、`OLED_SetColorMode`、`OLED_Brightness` | 低频 |
| `User/OLED_UI/Driver/Software_Driver/OLED.h` / `OLED.c` | 图形绘制库、多字号、区域裁剪渲染（`*Area`） | 一般不改 |
| `User/OLED_UI/Driver/Software_Driver/OLED_Fonts.h` / `OLED_Fonts.c` | UTF-8 字库与 32×32/64×64 图标位图（含自定义 `Image_car`） | 加图标/字模时改 |
| `Application/output_task.c` | 唯一允许操作 OLED 的任务：开机动画、`OLED_UI_Init(&MainMenuPage)`、20ms 节拍驱动、串口发数、状态页绘制 | 中频 |
| `Bsp/bsp_oled.c` / `bsp_oled.h` | 兼容薄封装；`oled_show()` 已置空，禁止其他任务抢占显存与 `hi2c1` | 一般不改 |
| `CMakeLists.txt` | 已排除旧版 `User/OLED.c` 与 `User/OLED_Data.c`，且 `User/OLED_UI/...` 头文件路径优先于 `User` | 勿回退顺序 |

> **注意**：仓库根目录 `User/` 下仍保留着旧文件 `OLED.c`、`OLED.h`、`OLED_Data.c`、`OLED_Data.h`，但已被 `CMakeLists.txt` 排除。**AI Agent 切勿编辑旧版 `User/OLED.*` 文件**，所有改动应在 `User/OLED_UI/` 下进行。

---

## 4. 硬件与运行架构约束

1. **显示硬件**：SSD1306 128×64 OLED，`I2C1`（`PB6`=SCL, `PB7`=SDA），400kHz，7-bit 地址写形式 `0x78`，`DMA1_Stream7` TX。
   - 理论整帧（1024B）I2C 传输耗时约 `25~28ms`，**最高实际刷屏率约 35 FPS**。
   - `OLED_FLIP_VERTICAL = 1`（画面旋转 180°），位于 `OLED_driver.h`。
2. **字符编码**：所有源文件均为 **UTF-8**，`OLED_Fonts.h` 中 `OLED_CHN_CHAR_WIDTH` 必须保持为 **`3`**（GB2312 为 2，本项目已统一转 UTF-8）。
3. **FreeRTOS 集成方式**：
   - 未引入原仓库的 `OLED_UI_Launcher.c`（避免与 CubeMX 生成的 `HAL_TIM_PeriodElapsedCallback` 冲突）。
   - 由 `Application/output_task.c` 的 `output_task`（栈大小 `1024 * 4` = 4KB，优先级 `osPriorityLow3`）统一驱动：
     - 每 **20ms**（基于 `osKernelGetTickCount()`）调用一次 `OLED_UI_InterruptHandler()` 和 `chassis_data_send(&huart2)`。
     - 每次循环调用一次 `OLED_UI_MainLoop()` + `osDelay(1)`。
4. **单任务独占原则**：
   - **禁止**在 `main_task`、`key_task`、`chassis_task` 等其他任务中直接调用 `OLED_*`、`OLED_Update()` 或操作 `OLED_DisplayBuf`。
   - 跨任务展示数据的正确方式：业务任务只写全局只读结构体/变量，由 `OLED_UI` 页面或 `General_ShowAuxiliaryFunction` 在 `output_task` 上下文中读取并绘制。
5. **编码器**：底盘 `bsp_encoder.c` 是电机测速编码器，不是菜单旋钮。`Encoder_Init/Enable/Disable` 均留空，`Encoder_Get()` 固定返回 `0`。

---

## 5. 修改与新增菜单标准流程

### 5.1 新增一个列表子菜单（以 `MotorDebugPage` 为例）

**步骤 1**：在 `User/OLED_UI/OLED_UI/OLED_UI_MenuData.h` 增加 `extern` 声明：
```c
extern MenuItem MotorDebugItems[];
extern MenuPage MotorDebugPage;
```

**步骤 2**：在 `User/OLED_UI/OLED_UI/OLED_UI_MenuData.c` 定义菜单项数组：
```c
MenuItem MotorDebugItems[] = {
    {.General_item_text = "使能底盘", .General_callback = MyEnableFunc, .General_SubMenuPage = NULL},
    {.General_item_text = "子菜单",   .General_callback = NULL,         .General_SubMenuPage = &SubPage},
    {.General_item_text = "调试开关", .General_callback = NULL,         .General_SubMenuPage = NULL, .List_BoolRadioBox = &debug_flag},
    {.General_item_text = "目标值",   .General_callback = NULL,         .General_SubMenuPage = NULL, .List_IntBox = &target_val},
    {.General_item_text = "PID_Kp",   .General_callback = NULL,         .General_SubMenuPage = NULL, .List_FloatBox = &kp_val},
    {.General_item_text = "[返回]",   .General_callback = OLED_UI_Back, .General_SubMenuPage = NULL},
    {.General_item_text = NULL}, /* 必须以此哨兵结尾！ */
};
```

**规则**：
- `General_callback` 与 `General_SubMenuPage` **互斥**：进子菜单时 `General_callback` 填 `NULL`；执行回调时 `General_SubMenuPage` 填 `NULL`。
- 数组最后一项**必须**是 `{.General_item_text = NULL}`，`GetMenuItemNum()` 靠它终止计数。

**步骤 3**：在 `OLED_UI_MenuData.c` 定义 `MenuPage`：
```c
MenuPage MotorDebugPage = {
    .General_MenuType = MENU_TYPE_LIST,
    .General_CursorStyle = REVERSE_ROUNDRECTANGLE,
    .General_FontSize = OLED_UI_FONT_12,          /* 8 / 12 / 16 / 20 */
    .General_ParentMenuPage = &MainMenuPage,      /* 返回键目标页面 */
    .General_LineSpace = 2,
    .General_MoveStyle = UNLINEAR,                /* 推荐 UNLINEAR，避免 PID_CURVE 过冲 */
    .General_MovingSpeed = SPEED,                 /* 0 表示瞬移 */
    .General_ShowAuxiliaryFunction = NULL,
    .General_MenuItems = MotorDebugItems,

    .List_MenuArea = {FULLSCREEN},
    .List_IfDrawFrame = true,
    .List_IfDrawLinePerfix = true,
    .List_StartPointX = 4,
    .List_StartPointY = 2,
};
```

**步骤 4**：在父菜单（如 `MainMenuItems` 或 `MoreMenuItems`）挂载入口项。若挂载在主菜单（`MENU_TYPE_TILES`），必须同时提供 `.Tiles_Icon = Image_xxx`。

### 5.2 更改开机首页

编辑 `Application/output_task.c`：
```c
OLED_UI_Init(&MainMenuPage); /* 改为目标页面指针，例如 &MonitorMenuPage */
```

### 5.3 删除菜单项

从对应的 `MenuItem[]` 数组中移除该行即可；保留结尾的 `{.General_item_text = NULL}`。若该项是某页面的唯一入口且不再需要，同步清理 `OLED_UI_MenuData.h` / `.c` 中对应声明与定义。

---

## 6. 添加自定义图标（32×32 磁贴）

`MainMenuPage` 使用 `Tiles_TileWidth = 32`、`Tiles_TileHeight = 32` 的图标，共 **128 字节**：
- 存储顺序：4 个 Page（每 Page 8 行像素），每个 Page 内按列从左到右 32 字节；每个字节 `bit0` 为该 Page 顶部像素，`bit7` 为底部像素。
- **极性约定**（与框架内置 `Image_setings` / `Image_more` / `Image_car` 一致）：`1`（`0xFF`）为背景空白，`0` 为图标线条/实体。

添加步骤：
1. 在 `User/OLED_UI/Driver/Software_Driver/OLED_Fonts.h` 声明：`extern const uint8_t Image_xxx[];`
2. 在 `User/OLED_UI/Driver/Software_Driver/OLED_Fonts.c` 定义 `const uint8_t Image_xxx[] = { ... };/*32*32 */`
3. 在 `MainMenuItems[]` 中设置 `.Tiles_Icon = Image_xxx`

---

## 7. 动画速度、手感与交互参数调优

| 参数 | 所在文件 | 当前值 | 调优建议 |
| :--- | :--- | :--- | :--- |
| `SPEED` | `OLED_UI_MenuData.c` | `12` | `UNLINEAR` 下每帧逼近 `0.02 * SPEED` 剩余距离；越大越快，建议 `8~15`，`0` 为无动画瞬移 |
| `General_MoveStyle` | 各 `MenuPage` | 主菜单为 `UNLINEAR` | **推荐 `UNLINEAR`**（无过冲）；`PID_CURVE` 因到达目标未清零积分项会导致左右来回过冲 |
| `FADEOUT_TIME` | `OLED_UI.h` | `20` | 渐隐转场每帧间隔（ms），共 6 步；`20` 约 120ms，想更快可设为 `10~15` |
| `LINE_SLIP_SPEED` | `OLED_UI.h` | `0.25` | 超长文本横向滚动速度，建议用 `1` 的整数倍或偶数分之一（如 `0.25` / `0.5`） |
| `PRESS_MOVE_SPEED` | `OLED_UI.h` | `8` | 长按上下键连翻间隔，**越小越快**（`1` 最快） |
| `CONTINUE_PRESS_MOVE_SPEED` | `OLED_UI.h` | `1` | 持续长按 `CONTINUE_PRESS_TIME`（2s）后的加速翻页间隔 |
| `IF_WAIT_ANIMATION_FINISH` | `OLED_UI.h` | `true` | 是否等上一项动画停稳再滚动长文本；改 `false` 更跟手 |
| `OLED_UI_KEY2_LONG_PRESS_MS` | `OLED_UI_Driver.h` | `800U` | `Key2` 判定为“返回”的长按阈值（ms） |

**前缀符号**（`OLED_UI.h`）：
- `FUNCTION_PREFIX` `"~"`（回调项）
- `SUBMENU_PREFIX` `">"`（子菜单项）
- `RADIO_PREFIX` `"*"`（单选/开关项）
- `NONE_PREFIX` `"-"`（无操作项）

---

## 8. 自定义状态页 / 实时监控页开发规范

以现有 `MonitorMenuPage` + `output_draw_status_page()` 为标准范例：

1. 将页面类型设为 **`MENU_TYPE_EMPTY`**，`.General_MovingSpeed = 0`，`.General_ParentMenuPage = &MainMenuPage`。
2. **必须**挂载一个仅含空哨兵的菜单项数组：
   ```c
   MenuItem MonitorMenuItems[] = {
       {.General_item_text = NULL},
   };
   ```
   否则 `GetMenuItemNum()` 会解引用空指针。
3. 绘制函数挂载到 `.General_ShowAuxiliaryFunction`，在绘制函数内部：
   - **不要调用 `OLED_Clear()`**（`OLED_UI_MainLoop()` 每帧开始已自动清屏）。
   - **不要调用 `OLED_Update()`**（`OLED_UI_MainLoop()` 每帧末尾已自动刷屏）。
   - 使用 `OLED_UI` 提供的字体宏：`OLED_6X8_HALF`、`OLED_7X12_HALF`、`OLED_8X16_HALF`、`OLED_10X20_HALF`（**不要**使用旧版的 `OLED_6X8` / `OLED_8X16`）。

---

## 9. 已修复问题与已知风险（AI Agent 必读）

### 已修复
1. **进入 `MENU_TYPE_EMPTY` 页面后无法返回（已修复）**  
   上游 `OLED_UI.c` 的 `RunFadeOut()` 在步骤 `0` 和步骤 `6` 只判断了 `MENU_TYPE_LIST` 与 `MENU_TYPE_TILES`，遗漏了 `MENU_TYPE_EMPTY`。现已在两处补齐 `|| CurrentMenuPage->General_MenuType == MENU_TYPE_EMPTY`。
2. **旧版 `OLED_Init` 栈数组 DMA 隐患（已修复）**  
   `OLED_driver.c` 已将初始化命令数组改为 `static const uint8_t init_cmd[]`，并改用 `OLED_WaitI2CReady()` 在 FreeRTOS 运行态下 `osDelay(1)` 等待就绪。
3. **`main_task` 直接调 `oled_show()` 并发抢占显存（已规避）**  
   `Bsp/bsp_oled.c` 中的 `oled_show()` 已置空。

### 已知风险（修改相关代码时务必留意）
1. **`OLED_UI.c` 中 `IntBoxValue` 缓冲区只有 5 字节（编译告警）**  
   位于 `User/OLED_UI/OLED_UI/OLED_UI.c` 的 `SetTargetCursor()` 和 `PrintMenuElements()`（约第 758、966 行）。如果给菜单项绑定了 `List_IntBox` 且数值为负数或大于 `9999`，`sprintf(IntBoxValue, "%d", ...)` 会越界。**使用大整数/负数 `List_IntBox` 前，务必将两处缓冲扩大到至少 `8` 字节（并建议改用 `snprintf`）。**
2. **`Key2` 可能被业务代码同时读取**  
   例如 `Application/main_task.c` 中存在等待 `Key2` 的调试代码（`while (HAL_GPIO_ReadPin(Key2_GPIO_Port, Key2_Pin) == GPIO_PIN_SET)`），而 `Application/key_task.c` 也在独立扫描 `Key1~Key4`（目前仅翻转 LED）。接入正式业务时应明确按键归属，避免同一颗按键同时触发菜单与运动控制。
3. **`SpringMenuPage` 仍为 `PID_CURVE`**  
   示例子菜单中的 `SpringMenuPage` 仍使用 `PID_CURVE`，如需消除过冲可一并改为 `UNLINEAR`。
4. **中文与编码**  
   任何新增中文菜单文本必须保存为 **UTF-8**，且对应汉字必须已存在于 `OLED_Fonts.c` 字库中，否则屏幕会漏字或乱码。

---

## 10. 构建与验证规范

- 在 VS Code 中优先使用 CMake Tools（AI Agent 使用 `Build_CMakeTools` 工具）构建。
- 当前构建基线参考：
  - 目标：`wuliu_f405rgt6.elf`
  - 链接参数已包含 `-u _printf_float`（`OLED_PrintfMix` 浮点格式化可直接工作）。
  - 参考占用：`RAM ≈ 65.4 KB / 128 KB (~50%)`，`FLASH ≈ 179.7 KB / 1 MB (~17%)`。
- 每次修改菜单结构、图标或按键驱动后，至少执行一次完整增量编译确认无新增 `error` 与链接冲突。

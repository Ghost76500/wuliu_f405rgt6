#include "position_task.h"
#include "cmsis_os2.h"
#include "gm65.h"
#include "bsp_buzzer_pwm.h"
#include "CAN_receive.h"
#include "bsp_servo_pwm.h"
#include "bsp_usart.h"
#include "bsp_oled.h"
#include "bsp_buzzer_pwm.h"
#include "visual_identity.h"
#include "Emm_V5.h"
#include "zdt_motor.h"
#include "tower.h"
#include <string.h>
#include "bsp_led.h"
#include "path_planning.h"

/*-----------------------------------变量定义---------------------------------------*/

uint8_t GET_TASK_TIME_OUT = 0; // 获取任务代码超时标志

char task_code_str[10] = "123"; 

/*-----------------------------------内部函数声明-----------------------------------*/

/*
 * @brief 获取任务代码
 * @param void
 * @retval void
 */
static void get_task_code(void);

/*
 * @brief 显示任务代码
 * @param void
 * @retval void
 */
static void show_task_code(void);

/*
 * @brief 决赛抓取三个地面随机物料
 * @param void
 * @retval void
 */
void grab_three_ground_materials(uint8_t color, uint8_t first);

bool Radar_PrepareBeforeStart(uint8_t selected_zone);

/*-----------------------------------函数实现-----------------------------------*/

void main_task(void *argument)
{
    //bsp_gimbal_angle_set(GIMBAL_INIT_ANGLE);
    //bsp_test_angle_set(500);

    osDelay(1000); // 任务启动延时，等待系统稳定，硬件复位
    can_chassis_ready_mode(); // 失能底盘can步进电机驱动板，调整位置
    bsp_gimbal_angle_set(GIMBAL_INIT_ANGLE); // 云台复位
    //bsp_gimbal_angle_set(GIMBAL_GREEN_ANGLE); // 云台转到绿色位置，准备放下夹爪，测试用
    //bsp_gripper_state_set(JIAZHUA_INIT); // 夹爪复位
    bsp_radar_angle_set(600);
    bsp_gripper_state_set(550);
    //bsp_gripper_state_set(JIAZHUA_DA_OPEN); // 夹爪完全张开，测试用
    uart_init_it(&huart5); // 初始化GM65串口中断接收
    visual_idle(); // 发送停止信息，告诉maixcam停止识别

    Motor_28_Move(QIAN, WAITING); // 夹爪伸出，检录姿态

    osDelay(1000); // 任务启动延时，等待外设、速度环、位置环完成初始化
    // 蜂鸣器响一下，提示任务开始
    // buzzer_rings(2000, 10, 500); // 2kHz频率，10音量，响500ms
    //identify_color_rings(50);
    //color_ring_calibration(50);
    //bsp_gripper_state_set(2500);
    //while(1){osDelay(100);}
    
    uint8_t tmp[7] = {50,49,51,0,51,50,49}; // 50为绿色，49为红色，51为蓝色
    //memcpy(color_task, tmp, sizeof(tmp));
    //bsp_radar_angle_set(2500); // 设置雷达舵机到中间位置
    //osDelay(2500); // 等待雷达舵机到位
    //bsp_radar_angle_set(500);
    
    bsp_led_toggle(CORE_ONE);
    //while (HAL_GPIO_ReadPin(Key1_GPIO_Port, Key1_Pin) == GPIO_PIN_SET){ osDelay(20);}
    bsp_led_toggle(CORE_ONE);
    if (!Radar_PrepareBeforeStart(1U)) {
        osDelay(10);/* 可用 RadarPath_GetLastError / RadarPath_GetLastPlanStatus 查看失败原因 */
    }
    radar_client_obstacle_result_t obs;
    if (RadarPath_ScanOnce(0U, &obs) == RADAR_PATH_OK) {
    /* 查看 obs.obstacle_count 以及每项 obs.obstacles[i]：
     * - x_mm, y_mm       : 障碍物在雷达场地坐标系中的毫米坐标
     * - grid_id          : 映射到的方格编号 (0~24，0xFF 表示在25格区域外)
     * - frame_hits       : 14圈中命中圈数
     * - confidence_percent: 置信度 (0~100)
     * - point_count      : 聚类点数
     */
    osDelay(10);
    }
    /* 2. 设置拐角旋转策略（默认就是 RADAR_TURN_AFTER_FIRST_SEGMENT） */
    RadarPath_SetTurnMode(RADAR_TURN_FRONT_BACK);
    osDelay(1000); // 等待雷达路径规划稳定
    bsp_led_toggle(CORE_ONE);
    while (HAL_GPIO_ReadPin(Key1_GPIO_Port, Key1_Pin) == GPIO_PIN_SET){ osDelay(20);}
    bsp_led_toggle(CORE_ONE);
    can_chassis_init();
    /*
    Update_OPS(0.0, 0.0, 0.0);osDelay(200);
    Chassis_Go_Pos(0.0, 1.5, QIANMIAN, 200);
    Chassis_Go_Pos(0.0, 0.0, QIANMIAN, 200);
    Chassis_Go_Pos(0.0, 1.2, QIANMIAN, 200);
    Chassis_Go_Pos(0.0, 0.0, QIANMIAN, 200);
    //Chassis_Go_Pos(-1.0, 0.0, QIANMIAN, 200);
    //Chassis_Go_Pos(0.0, 0.0, QIANMIAN, 200);*/
    
    Update_OPS(2.230, 0.132, 0.0);osDelay(200);
    
    //RadarPathStatus_t go_ret = Chassis_GoTo_Pos(4U, 14U, QIANMIAN, 200U); // 启停区1(格4) -> 原料区(格14)
    Chassis_GoTo_Pos(4U, 2U, YOUBIAN, 200U);
    Chassis_GoTo_Pos(2U, 14U, QIANMIAN, 200U);
    Chassis_GoTo_Pos(14U, 10U, HOUMIAN, 200U);
    Chassis_GoTo_Pos(10U, 22U, ZUOBIAN, 200U);
    Chassis_GoTo_Pos(22U, 14U, QIANMIAN, 200U); // 第一圈完成回到原料区
    Chassis_GoTo_Pos(14U, 10U, QIANMIAN, 200U);
    Chassis_GoTo_Pos(10U, 22U, ZUOBIAN, 200U);
    Chassis_GoTo_Pos(22U, 4U, QIANMIAN, 200U);
    Chassis_Go_Pos(2.230, 0.132, QIANMIAN, 200);

    can_chassis_ready_mode();
    while (HAL_GPIO_ReadPin(GPIOC, GPIO_PIN_9) == GPIO_PIN_SET) // 等待按下开始按键
    {
        osDelay(50);
    }
    osDelay(500);
    can_chassis_init(); // 使能底盘can步进电机驱动板

    for (;;)
    {
        /* 初赛 */
        osDelay(10);
        Chassis_Go_Pos(-0.15, 0.15, QIANMIAN, 200); // 出库
        Motor_28_Move(HOU, WAITING); // 收回机械臂
        Chassis_Go_Pos(-0.229, 0.77, QIANMIAN, 200); // 扫码位置
        get_task_code();
        show_task_code();

        Chassis_Go_Pos(-0.127, 1.475, QIANMIAN, 200); // 拿物料位置

        grab_turntable_B(color_task[0], 1);
        grab_turntable_B(color_task[1], 2);
        grab_turntable_B(color_task[2], 3);

//while(1){osDelay(100);}
        Chassis_Go_Pos(-0.175, 1.475, QIANMIAN, 200); // 稍微退后一点，避免出界
        Chassis_Go_Pos(-0.240, 1.076, ZUOBIAN, 200); // 跑图：二维码和物料盘之间的路口

        Chassis_Go_Pos(-1.904, 1.039, ZUOBIAN, 200); // 跑图：加工区
        Chassis_Go_Pos(-1.974, 1.039, HOUMIAN, 200); //  111111转向朝下,准备加工物料

        // 这里是第一轮加工物料的代码
        //color_ring_calibration(50); // 校准色环
        
        grab_materials_car(1, 0);
        put_materials_ground(color_task[0],0);
        grab_materials_car(2, 0);
		put_materials_ground(color_task[1],0);
		grab_materials_car(3, 0);
		put_materials_ground(color_task[2],0);

        grab_materials_ground(color_task[0],0);
		put_materials_car(1);
		grab_materials_ground(color_task[1],0);
		put_materials_car(2);
		grab_materials_ground(color_task[2],0); 
		put_materials_car(3);

        reset_posture();

        //Update_OPS(-1.960, 1.049, 0.0); // 加工区更新坐标

        Chassis_Go_Pos(-1.887, 1.887, HOUMIAN, 200); // 跑图：地图左上角
        Chassis_Go_Pos(-1.887, 1.887, ZUOBIAN, 200); // 转向朝左
//while(1){osDelay(100);}
        Chassis_Go_Pos(-1.079, 1.965, ZUOBIAN, 200); // 22222放置区

        //color_ring_calibration(50); // 校准色环
        // 这里是放物料的代码
        grab_materials_car(1, 0);
        put_materials_ground(color_task[0],0);
        grab_materials_car(2, 0);
		put_materials_ground(color_task[1],0);
		grab_materials_car(3, 0);
		put_materials_ground(color_task[2],0);
        reset_posture();
        //Update_OPS(-1.079, 1.965, 0.0); // 放置区更新坐标

        Chassis_Go_Pos(-0.163, 1.857, ZUOBIAN, 200); // 地图右上角
        Chassis_Go_Pos(-0.163, 1.857, QIANMIAN, 200); // 转向朝前

        // 开始第二圈
        Chassis_Go_Pos(-0.122, 1.475, QIANMIAN, 200); // 拿物料位置

        grab_turntable_B(color_task[4], 1);
        grab_turntable_B(color_task[5], 2);
        grab_turntable_B(color_task[6], 3);
//while(1){osDelay(100);}
        Chassis_Go_Pos(-0.175, 1.475, QIANMIAN, 200); // 稍微退后一点，避免出界
        Chassis_Go_Pos(-0.240, 1.076, ZUOBIAN, 200); // 跑图：二维码和物料盘之间的路口

        Chassis_Go_Pos(-1.904, 1.039, ZUOBIAN, 200); // 跑图：加工区
        Chassis_Go_Pos(-1.974, 1.039, HOUMIAN, 200); // 111111转向朝下，准备加工物料

        // 这里是第二轮加工物料的代码
        //color_ring_calibration(50); // 校准色环
        
        //while(1){osDelay(100);}
        grab_materials_car(1, 0);
        put_materials_ground(color_task[4],0);
        grab_materials_car(2, 0);
		put_materials_ground(color_task[5],0);
		grab_materials_car(3, 0);
		put_materials_ground(color_task[6],0);

        grab_materials_ground(color_task[4],1);
		put_materials_car(1);
		grab_materials_ground(color_task[5],0);
		put_materials_car(2);
		grab_materials_ground(color_task[6],0); 
		put_materials_car(3);

        Chassis_Go_Pos(-1.887, 1.887, HOUMIAN, 200); // 跑图：地图左上角
        Chassis_Go_Pos(-1.887, 1.887, ZUOBIAN, 200); // 转向朝左

        Chassis_Go_Pos(-1.079, 1.965, ZUOBIAN, 200); // 22222放置区

        // 这里是放物料叠叠乐的代码
        color_materials_calibration(50, 1);
        grab_materials_car(1, 0);
        put_materials_materials(color_task[4], 0);
        grab_materials_car(2, 0);
		put_materials_materials(color_task[5], 0);
		grab_materials_car(3, 0);
		put_materials_materials(color_task[6], 0);

        reset_posture();

        //Update_OPS(-1.079, 1.965, 0.0); // 放置区更新坐标


        Chassis_Go_Pos(-0.163, 1.857, ZUOBIAN, 200); // 地图右上角
        Chassis_Go_Pos(-0.163, 1.857, QIANMIAN, 200); // 转向朝前

        Chassis_Go_Pos(-0.15, 0.15, QIANMIAN, 200); // 准备入库
        Chassis_Go_Pos(0.0, 0.0, QIANMIAN, 200); // 入库
        

        while(1){osDelay(100);}
    }
}

/* 示例：按键选中区号（1 或 2）后依次完成选区、校准、扫描、批量路径填表 */
bool Radar_PrepareBeforeStart(uint8_t selected_zone)
{
    radar_client_calibration_t cal_info;
    radar_client_grid_result_t grid_info;
    uint8_t failed_idx = 0U;

    /* 1. 选定出发区 (1 或 2) */
    if (RadarPath_SelectZone(selected_zone, 0U) != RADAR_PATH_OK) {
        return false;
    }

    /* 2. 两点校准（可选：如在专门的校准按键中单独调用 RadarPath_Calibrate） */
    //if (RadarPath_Calibrate(0U, &cal_info) != RADAR_PATH_OK) {
    //    return false;
    //}
    //while (HAL_GPIO_ReadPin(Key1_GPIO_Port, Key1_Pin) == GPIO_PIN_SET){osDelay(20);bsp_led_toggle(CORE_ONE);}
    /* 3. 方格扫描（更新场地障碍到雷达 Flash） */
    RadarPathStatus_t grid_ret = RadarPath_GridScan(0U, &grid_info);
    if (grid_ret != RADAR_PATH_OK) {
        return false;
    }

    /* 4. 按选定出发区配置预设路径表并批量规划填入内存 */
    static const RadarRoutePair_t zone1_routes[] = {
        { 4U,  14U },
        { 4U,  10U },
        { 4U,  22U },
        { 14U, 10U },
        { 10U, 22U },
        { 22U, 14U },
        { 10U, 14U },
        { 14U, 22U },
        { 22U, 4U  },
        { 10U, 4U  },
        { 14U, 4U  }
    };
    static const RadarRoutePair_t zone2_routes[] = {
        { 0U,  14U },
        { 0U,  10U },
        { 0U,  22U },
        { 14U, 10U },
        { 10U, 22U },
        { 22U, 14U },
        { 10U, 14U },
        { 14U, 22U },
        { 22U, 0U  },
        { 10U, 0U  },
        { 14U, 0U  }
    };
    const RadarRoutePair_t *zone_routes = (selected_zone == 1U) ? zone1_routes : zone2_routes;
    uint8_t zone_route_count = (selected_zone == 1U)
        ? (uint8_t)(sizeof(zone1_routes) / sizeof(zone1_routes[0]))
        : (uint8_t)(sizeof(zone2_routes) / sizeof(zone2_routes[0]));

    if (RadarPath_ConfigurePresetRoutes(zone_routes, zone_route_count) != RADAR_PATH_OK) {
        return false;
    }

    RadarPathStatus_t plan_ret = RadarPath_PlanPresetRoutes(0U, &failed_idx);
    if (plan_ret != RADAR_PATH_OK) {
        /* failed_idx 指示哪一段预设路线规划失败，可通过 RadarPath_GetLastPlanStatus 查看原因 */
        return false;
    }

    return true;
}

static void get_task_code(void)
{
    while(color_task[0] + color_task[5] == 0)  
    {
		osDelay(50); 
	    GET_TASK_TIME_OUT++;
		if (GET_TASK_TIME_OUT >= 60)  // 超过3秒还没有接收到任务代码，前后动一下
		{
            Chassis_Go_Pos(-0.223, 0.77, QIANMIAN, 200);
            Chassis_Go_Pos(-0.223, 0.77, QIANMIAN, 200);
			GET_TASK_TIME_OUT = 0;
		}
	}
}

static void show_task_code(void)
{
    oled_show(color_task);
    osDelay(200);
}

void grab_three_ground_materials(uint8_t color, uint8_t first)
{
    // 开始识别物料
    color_materials_calibration(color, 2);
    osDelay(10);
    if (visual_data_timeout == 0) // 如果视觉识别成功，直接返回
    {
        return;
    }
    // 输入识别中间物料的坐标

    color_materials_calibration(color, 2);
    osDelay(10);
    if (visual_data_timeout == 0) // 如果视觉识别成功，直接返回
    {
        return;
    }
    // 输入识别右边物料的坐标
    
    color_materials_calibration(color, 2);
}

void put_final_plate_material(uint8_t color, uint8_t first)
{
    // 开始识别物料
    color_materials_calibration(color, 1);
}

void grab_turntable_test(void)
{
    osDelay(100);
    gimbal_turn(7, 1400); // 云台转到拿物料位置，7对应拿物料位置，放下夹爪
    bsp_gripper_state_set(JIAZHUA_DA_OPEN); // 夹爪完全张开
    osDelay(100);

    // 降下夹爪抓物料
    Emm_V5_Pos_Control(1, Motor_35_DOWN, 3000, 245, 21200, false, false);
    osDelay(1200);
    bsp_gripper_state_set(JIAZHUA_CLOSE);
    Emm_V5_Pos_Control(1, Motor_35_UP, 3000, 245, 21200, false, false);
    osDelay(1200);
    gimbal_turn(1, 1400); // 放到一号位
    Emm_V5_Pos_Control(1, Motor_35_DOWN, 3000, 245, 9500, false, false);
    osDelay(800);
    bsp_gripper_state_set(JIAZHUA_XIAO_OPEN);
    Emm_V5_Pos_Control(1, Motor_35_UP, 3000, 245, 9500, false, false);
    osDelay(800);
    bsp_gripper_state_set(JIAZHUA_CLOSE);
    // 1松开夹爪2恢复位置
        
    
    visual_idle(); // 发送停止信息，告诉maixcam停止识别
    

    osDelay(1500);
}
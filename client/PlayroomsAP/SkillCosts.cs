namespace PlayroomsAP;

public static class SkillCosts
{
    public static System.Collections.Generic.Dictionary<string, int[]> Event;
    public static System.Collections.Generic.Dictionary<string, int[]> Levels => Event ?? Main;

    static readonly System.Collections.Generic.Dictionary<string, int[]> Main = new()
    {
        ["ball_capacity"] = new[] { 60, 140, 190, 440, 1400 },
        ["ball_collect_interval"] = new[] { 60, 140, 190, 350, 490 },
        ["ball_submit_speed"] = new[] { 80, 160, 200, 250, 490 },
        ["ballvent_force"] = new[] { 200, 350, 540, 1000, 2150 },
        ["ballvent_range"] = new[] { 200, 350, 540, 1000, 2150 },
        ["ballvent_speed"] = new[] { 200, 350, 490, 1100, 2150 },
        ["ballvent_throughput"] = new[] { 190, 350, 490, 1100, 2150 },
        ["coffee_duration"] = new[] { 200, 250, 250, 300, 650 },
        ["coffee_effects"] = new[] { 200, 250, 250, 300, 750 },
        ["day_duration"] = new[] { 90, 190, 440, 490, 1500 },
        ["flashlight_battery"] = new[] { 150, 150, 250, 420, 800 },
        ["flashlight_brightness"] = new[] { 190, 190, 250, 420, 800 },
        ["flashlight_range"] = new[] { 300, 300, 300, 420, 850 },
        ["flashlight_recharge"] = new[] { 200, 200, 250, 420, 850 },
        ["fruit_duration"] = new[] { 220, 250, 320, 650, 1050 },
        ["fruit_variety"] = new[] { 220, 320, 800 },
        ["handvac_auto_upload"] = new[] { 800, 900, 1500, 2150, 2500 },
        ["handvac_cone"] = new[] { 800, 900, 1500, 2150, 2600 },
        ["handvac_range"] = new[] { 800, 900, 1500, 2150, 2500 },
        ["handvac_suction"] = new[] { 800, 950, 1500, 2150, 2500 },
        ["handvac_tank"] = new[] { 800, 900, 1600, 2150, 2500 },
        ["hold_collect"] = new[] { 60 },
        ["interact_range"] = new[] { 80, 160, 190, 250, 490 },
        ["light_transition_interval"] = new[] { 90, 200, 200, 280, 700 },
        ["multi_ball_collect"] = new[] { 40, 90, 300, 350, 490 },
        ["robot_battery"] = new[] { 550, 650, 960, 1750, 2500 },
        ["robot_capacity"] = new[] { 550, 650, 1300, 1750, 2500 },
        ["robot_carry"] = new[] { 550, 650, 1300, 1750, 2500 },
        ["robot_charge"] = new[] { 550, 650, 1300, 1750, 2600 },
        ["robot_speed"] = new[] { 550, 650, 1400, 1750, 2600 },
        ["robot_unload"] = new[] { 550, 650, 1400, 1900, 2500 },
        ["scanner_cooldown"] = new[] { 200, 220, 320, 650, 1000 },
        ["scanner_duration"] = new[] { 200, 220, 320, 650, 1000 },
        ["scanner_range"] = new[] { 200, 250, 320, 650, 1000 },
        ["shovel_handle"] = new[] { 180, 350, 540, 960, 2050 },
        ["shovel_push"] = new[] { 170, 350, 540, 1000, 2050 },
        ["shovel_sweep_interval"] = new[] { 180, 350, 490, 1000, 2050 },
        ["shovel_width"] = new[] { 170, 350, 540, 1000, 2050 },
        ["sprint_endurance"] = new[] { 300, 300, 380, 450, 1200 },
        ["sprint_speed"] = new[] { 150, 190, 380, 560, 1200 },
        ["vacuum_auto_upload"] = new[] { 400, 450, 670, 1400, 2250 },
        ["vacuum_capacity"] = new[] { 400, 450, 670, 1400, 2350 },
        ["vacuum_radius"] = new[] { 400, 450, 670, 1400, 2350 },
        ["vacuum_speed"] = new[] { 400, 450, 670, 1400, 2350 },
    };
}

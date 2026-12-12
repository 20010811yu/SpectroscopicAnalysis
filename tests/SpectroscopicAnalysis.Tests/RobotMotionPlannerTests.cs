using SpectroscopicAnalysis.Host.RobotMonitor;
using SpectroscopicAnalysis.Host.Workflow;

namespace SpectroscopicAnalysis.Tests;

/// <summary>
/// 机器人运动规划器单元测试（主控台三维动画核心）：
/// 插值端点/单调性、点位命令、状态编排序列映射、失败冻结与恢复。
/// </summary>
public class RobotMotionPlannerTests
{
    /// <summary>推进至静止（步长 0.04s，最多 30 秒防死循环）。</summary>
    private static void AdvanceUntilIdle(RobotMotionPlanner planner)
    {
        for (var i = 0; i < 750 && planner.IsMoving; i++)
        {
            planner.Advance(0.04);
        }
    }

    [Fact]
    public void MoveTo_UnknownStation_ReturnsFalse()
    {
        var planner = new RobotMotionPlanner();
        Assert.False(planner.MoveTo("不存在的点位"));
    }

    [Fact]
    public void MoveTo_GestureEndsAtTransitPose()
    {
        // 完整作业动作（前往→到位→驻留→抬起）终点为接近姿态（悬停在标记上方）
        var planner = new RobotMotionPlanner();
        Assert.True(planner.MoveTo("抓取位"));
        Assert.False(string.IsNullOrEmpty(planner.CurrentStationName));

        AdvanceUntilIdle(planner);

        var station = RobotStations.Points.First(p => p.Name == "抓取位");
        Assert.Equal(station.Transit, planner.Current);
        Assert.False(planner.IsMoving);
        Assert.Equal("待机", planner.CurrentAction);
        Assert.Null(planner.CurrentStationName);
    }

    [Fact]
    public void MoveTo_GesturePassesThroughWorkPose()
    {
        // 序列中存在法兰落到标记的工作姿态段：驻留段起终点均为 Work
        var planner = new RobotMotionPlanner();
        var station = RobotStations.Points.First(p => p.Name == "光谱仪位");
        planner.MoveTo(station.Name);

        // 推进足够长时间后必经过 Work 位姿（驻留段全程保持 Work）；
        // 逐小步推进并在 Work 附近取样
        var reachedWork = false;
        for (var i = 0; i < 400 && planner.IsMoving; i++)
        {
            planner.Advance(0.04);
            if (planner.Current.MaxDelta(station.Work) < 1e-6)
            {
                reachedWork = true;
                break;
            }
        }

        Assert.True(reachedWork, "动作序列未经过工作位姿（法兰未落到标记）");
    }

    [Fact]
    public void Advance_StartPoseAtBeginning_SmoothstepEasing()
    {
        var planner = new RobotMotionPlanner();
        var start = planner.Current;
        planner.MoveTo("光谱仪位");

        // 起始瞬间：smoothstep 端点零速度 → 位姿近似起点（1ms 内位移 < 0.01°）
        planner.Advance(0.001);
        Assert.True(start.MaxDelta(planner.Current) < 0.01,
            $"起始位移过大：{start.MaxDelta(planner.Current)}°");
    }

    [Fact]
    public void Advance_ProgressIsMonotonic()
    {
        var planner = new RobotMotionPlanner();
        planner.MoveTo("铣削位");
        var previous = planner.Current.J1;
        for (var i = 0; i < 60; i++)
        {
            planner.Advance(0.04);
            // J1 由 0→42 单调递增（smoothstep 在 [0,1] 单调）
            Assert.True(planner.Current.J1 >= previous - 1e-9, $"J1 出现回退：{previous} → {planner.Current.J1}");
            previous = planner.Current.J1;
        }
    }

    [Fact]
    public void ApplyWorkflowState_Preparing_PlaysPickSequence()
    {
        var planner = new RobotMotionPlanner();
        planner.ApplyWorkflowState(TaskState.Preparing);
        Assert.True(planner.IsMoving);

        AdvanceUntilIdle(planner);
        // 序列终点回到原点（抓取位驻留后返回）
        Assert.Equal(RobotPose.Home, planner.Current);
    }

    [Fact]
    public void ApplyWorkflowState_SameState_IsIdempotent()
    {
        var planner = new RobotMotionPlanner();
        planner.ApplyWorkflowState(TaskState.Preparing);
        var poseAfterHalfSecond = planner.Current;
        planner.Advance(0.5);
        poseAfterHalfSecond = planner.Current;
        // 同状态重复推送不重置队列（主循环 500ms 幂等）
        planner.ApplyWorkflowState(TaskState.Preparing);
        var poseBefore = planner.Current;
        planner.Advance(0.001);
        Assert.NotEqual(poseBefore, planner.Current);
        _ = poseAfterHalfSecond;
    }

    [Fact]
    public void ApplyWorkflowState_Failed_FreezesMotion()
    {
        var planner = new RobotMotionPlanner();
        planner.ApplyWorkflowState(TaskState.Preparing);
        planner.Advance(0.5);
        var frozenPose = planner.Current;

        planner.ApplyWorkflowState(TaskState.Failed);
        Assert.False(planner.IsMoving);
        Assert.Equal("异常停止", planner.CurrentAction);

        // 冻结期间位姿保持不变
        planner.Advance(1.0);
        planner.Advance(1.0);
        Assert.Equal(frozenPose, planner.Current);
    }

    [Fact]
    public void FailedThenManualMove_Recovers()
    {
        var planner = new RobotMotionPlanner();
        planner.ApplyWorkflowState(TaskState.Failed);
        Assert.False(planner.IsMoving);

        // 手动点位解冻恢复
        Assert.True(planner.MoveTo("原点"));
        Assert.True(planner.IsMoving);
        AdvanceUntilIdle(planner);
        Assert.Equal(RobotPose.Home, planner.Current);
    }

    [Fact]
    public void ApplyWorkflowState_Completed_ReturnsHomeFromAnyPose()
    {
        var planner = new RobotMotionPlanner();
        planner.MoveTo("归档位");
        AdvanceUntilIdle(planner);
        Assert.NotEqual(RobotPose.Home, planner.Current);

        planner.ApplyWorkflowState(TaskState.Completed);
        AdvanceUntilIdle(planner);
        Assert.Equal(RobotPose.Home, planner.Current);
    }

    [Fact]
    public void MoveTo_DuringWorkflowSequence_TakesOverImmediately()
    {
        var planner = new RobotMotionPlanner();
        planner.ApplyWorkflowState(TaskState.Preparing);
        planner.Advance(0.3);

        // 手动点位接管：完整动作终点为接近姿态（序列被清空）
        Assert.True(planner.MoveTo("归档位"));
        AdvanceUntilIdle(planner);
        Assert.Equal(RobotStations.Points.First(p => p.Name == "归档位").Transit, planner.Current);
    }

    [Fact]
    public void MoveTo_ManualGestureSurvivesWorkflowStates()
    {
        // 手动作业未走完时，工作流状态编排挂起（仅 Failed 打断）——点击动作保证完整执行
        var planner = new RobotMotionPlanner();
        Assert.True(planner.MoveTo("光谱仪位"));
        planner.ApplyWorkflowState(TaskState.Preparing);
        planner.Advance(0.5);
        Assert.True(planner.IsMoving);

        // 推进到走完手动序列：期间不受 Preparing 序列影响，终点为光谱仪位接近姿态
        AdvanceUntilIdle(planner);
        var station = RobotStations.Points.First(p => p.Name == "光谱仪位");
        Assert.Equal(station.Transit, planner.Current);
        Assert.Null(planner.CurrentStationName);
    }

    [Fact]
    public void MoveDuration_ScalesWithDeltaAndClamps()
    {
        var home = RobotPose.Home;
        var tiny = new RobotPose(J1: 1, J2: 0, J3: 0, J4: 0, J5: 0, J6: 0);
        var huge = new RobotPose(J1: 500, J2: 0, J3: 0, J4: 0, J5: 0, J6: 0);
        Assert.Equal(RobotStations.MinMoveSeconds, RobotStations.MoveDuration(home, tiny), 6);
        Assert.Equal(RobotStations.MaxMoveSeconds, RobotStations.MoveDuration(home, huge), 6);
        // 中等差值按时长公式线性
        var mid = new RobotPose(J1: 45, J2: 0, J3: 0, J4: 0, J5: 0, J6: 0);
        Assert.Equal(1.0, RobotStations.MoveDuration(home, mid), 6);
    }

    [Fact]
    public void Advance_MidpointMatchesSmoothstepHalf()
    {
        // smoothstep(0.5)=0.5：半程时刻位姿应恰为起终点中点（经公共 API 验证插值与缓动）
        var planner = new RobotMotionPlanner();
        planner.MoveTo("铣削位");   // J1: 0 → 42
        var target = RobotStations.Points.First(p => p.Name == "铣削位").Work;
        var duration = RobotStations.MoveDuration(RobotPose.Home, target);
        planner.Advance(duration / 2);
        Assert.Equal(target.J1 / 2, planner.Current.J1, 6);
    }
}

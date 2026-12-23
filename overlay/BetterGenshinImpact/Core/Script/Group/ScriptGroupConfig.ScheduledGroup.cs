using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BetterGenshinImpact.Core.Script.Group;

// 한국어판: 그룹 설정에 '정한 시각에 다른 그룹 실행'을 더한다. 그룹 파일의 config.scheduledGroup 에 저장된다.
public partial class ScriptGroupConfig
{
    [ObservableProperty]
    private ScheduledGroupConfig _scheduledGroup = new();
}

/// <summary>한국어판: 정한 시각에 하던 작업을 멈추고 실행할 그룹</summary>
[Serializable]
public partial class ScheduledGroupConfig : ObservableObject
{
    [ObservableProperty]
    private bool _enabled;

    /// <summary>멈출 시각(PC 시각)</summary>
    [ObservableProperty]
    private int _hour;

    [ObservableProperty]
    private int _minute = 50;

    /// <summary>실행할 그룹의 이름</summary>
    [ObservableProperty]
    private string _groupName = string.Empty;
}

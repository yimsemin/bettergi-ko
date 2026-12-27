using System;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>한국어판: 생일 편지가 오는 새벽 1시 앞뒤로 게임을 한국어로 두는 시간(PC 시각)</summary>
public static class BirthdayMailTime
{
    public static readonly TimeSpan Start = new(0, 50, 0);
    public static readonly TimeSpan End = new(1, 10, 0);

    /// <summary>게임을 한국어로 두고 기다리는 시간 안인가</summary>
    public static bool IsWaiting(DateTime now) => now.TimeOfDay >= Start && now.TimeOfDay < End;

    /// <summary>다음에 작업을 멈출 때. 지금이 기다리는 시간 안이고 아직 처리하지 않았으면 오늘의 시작 시각이다.</summary>
    /// <param name="handled">마지막으로 처리를 마친 시작 시각. 없으면 null</param>
    public static DateTime NextStart(DateTime now, DateTime? handled)
    {
        var today = now.Date + Start;
        return now < now.Date + End && !(handled >= today) ? today : today.AddDays(1);
    }

    /// <summary>NextStart 와 같되, 건너뛰기로 한 날이면 그다음 날로 넘긴다.</summary>
    /// <param name="skipped">'이번만 건너뛰기'를 누른 날. 없으면 null</param>
    public static DateTime NextStart(DateTime now, DateTime? handled, DateTime? skipped)
    {
        var next = NextStart(now, handled);
        return next.Date == skipped?.Date ? next.AddDays(1) : next;
    }
}

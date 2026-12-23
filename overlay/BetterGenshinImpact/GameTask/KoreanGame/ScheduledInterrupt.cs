using System;
using System.Threading;
using System.Threading.Tasks;

namespace BetterGenshinImpact.GameTask.KoreanGame;

/// <summary>
/// 한국어판: 정한 시각이 되면 하던 작업을 멈추고, 끼워 넣은 일을 마친 뒤 그 작업을 처음부터 다시 실행한다.
/// 게임이나 화면에 기대지 않는 흐름만 둔다(tests/korean-game 에서 검사한다).
/// </summary>
public static class ScheduledInterrupt
{
    /// <summary>정한 시각이 지난 뒤에도 이 시간 안에 작업을 시작하면 끼워 넣은 일부터 한다.</summary>
    public static readonly TimeSpan LateStart = TimeSpan.FromMinutes(30);

    /// <summary>멈추라고 한 뒤 이 시간이 지나도 작업이 끝나지 않으면 알린다.</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(2);

    /// <summary>다음에 멈출 때. 방금 지난 시각을 아직 처리하지 않았으면 그 시각을 돌려준다.</summary>
    /// <param name="handled">마지막으로 처리를 마친 시각. 없으면 null</param>
    public static DateTime NextDue(DateTime now, TimeSpan timeOfDay, DateTime? handled)
    {
        var last = now.Date + timeOfDay;
        if (last > now) last = last.AddDays(-1);
        return now - last < LateStart && !(handled >= last) ? last : last.AddDays(1);
    }

    /// <param name="item">실행할 작업. 받은 토큰이 취소되면 멈춰야 한다</param>
    /// <param name="interrupt">끼워 넣은 일. 하던 작업을 멈추고 왔으면 true 를 받는다</param>
    /// <param name="nextDue">다음에 멈출 때</param>
    /// <param name="markHandled">끼워 넣은 일을 끝까지 마친 때 부른다</param>
    /// <param name="canStop">false 면 작업을 도중에 멈추지 않는다</param>
    /// <param name="isPaused">사용자가 일시정지했으면 true. 재개할 때까지 멈추는 것을 미룬다</param>
    /// <param name="onStuck">멈추라고 했는데 작업이 끝나지 않을 때 부른다</param>
    public static async Task RunAsync(Func<CancellationToken, Task> item, Func<bool, Task> interrupt,
        Func<DateTime> nextDue, Action<DateTime> markHandled, bool canStop,
        Func<bool> isPaused, Action onStuck, CancellationToken ct,
        Func<DateTime>? clock = null, TimeSpan? poll = null, TimeSpan? stuckAfter = null)
    {
        var now = clock ?? (() => DateTime.Now);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var due = nextDue();
            if (now() >= due)
            {
                await interrupt(false);
                ct.ThrowIfCancellationRequested();
                markHandled(due);
                continue;
            }

            if (!canStop)
            {
                await item(ct);
                return;
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var finished = new CancellationTokenSource();
            var fired = false;
            var watch = Task.Run(async () =>
            {
                // 절전에서 깨어나거나 시계가 바뀌어도 맞도록 짧게 나누어 PC 시각을 다시 본다.
                while (now() < due || isPaused())
                {
                    await Task.Delay(poll ?? TimeSpan.FromSeconds(1), finished.Token);
                }

                Volatile.Write(ref fired, true);
                await stop.CancelAsync();
                await Task.Delay(stuckAfter ?? StuckAfter, finished.Token);
                onStuck();
            });
            try
            {
                await item(stop.Token);
            }
            catch (Exception) when (Volatile.Read(ref fired) && !ct.IsCancellationRequested)
            {
                // 우리가 멈춘 것이다. 아래에서 끼워 넣은 일을 하고 다시 실행한다.
            }
            finally
            {
                await finished.CancelAsync();
                try
                {
                    await watch;
                }
                catch (Exception)
                {
                    // 작업이 먼저 끝나 감시를 그만둔 것이거나, 취소를 받은 쪽의 정리 오류다.
                }
            }

            // 작업이 취소를 오류 없이 삼키고 끝날 수 있어, 멈추라고 했으면 정상 종료여도 다시 실행한다.
            if (!Volatile.Read(ref fired))
            {
                return;
            }

            ct.ThrowIfCancellationRequested();
            await interrupt(true);
            ct.ThrowIfCancellationRequested();
            markHandled(due);
        }
    }
}

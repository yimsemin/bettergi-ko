using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BetterGenshinImpact.GameTask.KoreanGame;

// 한국어판: 정한 시각에 하던 작업을 멈추고, 끼워 넣은 일을 마친 뒤 그 작업을 처음부터 실행한다.
public static class ScheduledInterrupt
{
    // 한국어판: 작업을 멈추기 전 실행 여부를 확인하고, 여러 일이 밀렸으면 목록의 앞쪽부터 처리한다.
    public sealed record Interrupt(Func<DateTime> NextDue, Func<bool, Task> Run, Action<DateTime> MarkHandled,
        Func<DateTime, bool>? ShouldRun = null, Action? OnPaused = null, Action? OnStuck = null);

    // 한국어판: 작업에 취소를 보낸 뒤 이만큼 지나도 안 끝나면 알린다.
    public static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(2);

    // 한국어판: 일을 하나 처리할 때마다 시각과 우선순위를 다시 확인한다.
    public static async Task RunAsync(Func<CancellationToken, Task> item, IReadOnlyList<Interrupt> interrupts,
        bool canStop, Func<bool> isPaused, CancellationToken ct, Func<DateTime>? clock = null,
        TimeSpan? poll = null, TimeSpan? stuckAfter = null, Func<Exception, bool>? stopsGroup = null)
    {
        var now = clock ?? (() => DateTime.Now);
        var interval = poll ?? TimeSpan.FromSeconds(1);
        var stopped = false;
        (Interrupt Work, DateTime Due)? pending = null;
        (Interrupt Work, DateTime Due)? Ready()
        {
            foreach (var work in interrupts)
            {
                var alreadySelected = ReferenceEquals(pending?.Work, work);
                var due = alreadySelected ? pending!.Value.Due : work.NextDue();
                if (due == DateTime.MaxValue || now() < due) continue;
                if (isPaused())
                {
                    work.OnPaused?.Invoke();
                    return null;
                }
                if (alreadySelected || work.ShouldRun?.Invoke(due) != false) return (work, due);
            }
            return null;
        }

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            if (Ready() is { } ready)
            {
                ct.ThrowIfCancellationRequested();
                if (ReferenceEquals(pending?.Work, ready.Work)) pending = null;
                await ready.Work.Run(stopped);
                ct.ThrowIfCancellationRequested();
                ready.Work.MarkHandled(ready.Due);
                stopped = false;
                continue;
            }

            if (pending != null)
            {
                await Task.Delay(interval, ct);
                continue;
            }

            if (!canStop)
            {
                await item(ct);
                return;
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            using var finished = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var fired = false;
            var watch = Task.Run(async () =>
            {
                while (true)
                {
                    finished.Token.ThrowIfCancellationRequested();
                    if (Ready() is { } next)
                    {
                        finished.Token.ThrowIfCancellationRequested();
                        pending = next;
                        Volatile.Write(ref fired, true);
                        try
                        {
                            await stop.CancelAsync();
                        }
                        catch (AggregateException)
                        {
                            // 한국어판: 작업의 취소 콜백이 실패해도 작업이 끝나기를 기다린다.
                        }
                        await Task.Delay(stuckAfter ?? StuckAfter, finished.Token);
                        next.Work.OnStuck?.Invoke();
                        return;
                    }

                    await Task.Delay(interval, finished.Token);
                }
            });
            try
            {
                await item(stop.Token);
            }
            catch (Exception e) when (Volatile.Read(ref fired) && !ct.IsCancellationRequested && stopsGroup?.Invoke(e) != true)
            {
                // 한국어판: 끼워 넣으려고 보낸 취소의 정리 오류까지 흡수한다.
            }
            finally
            {
                await finished.CancelAsync();
                try
                {
                    await watch;
                }
                catch (OperationCanceledException) when (finished.IsCancellationRequested)
                {
                    // 한국어판: 작업이 끝나 시각 감시를 끝냈다.
                }
            }

            // 한국어판: 작업이 취소를 삼키고 끝나도 멈춘 자리에서 다시 시작한다.
            if (!Volatile.Read(ref fired)) return;
            stopped = true;
        }
    }
}

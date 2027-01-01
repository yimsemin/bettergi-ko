using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BetterGenshinImpact.Core.Config;
using BetterGenshinImpact.Core.Script.Group;
using BetterGenshinImpact.GameTask.AutoGeniusInvokation.Exception;
using BetterGenshinImpact.GameTask.Common.Job;
using BetterGenshinImpact.GameTask.KoreanGame;
using BetterGenshinImpact.GameTask.Runtime;
using BetterGenshinImpact.Service.Ui;
using Microsoft.Extensions.Logging;

namespace BetterGenshinImpact.Service;

public partial class ScriptService
{
    // 한국어판: 시각이 되어도 대상 그룹을 실행할 이유가 있을 때에만 작업을 멈춘다.
    private ScheduledInterrupt.Interrupt ScheduledGroupInterrupt(GameRuntime runtime, ScriptGroupProject project,
        RestorePoint restore, ScheduledGroupPlan plan, CancellationToken ct)
    {
        var config = ScheduledGroupConfig.Instance;
        var settings = config.Read();
        return new ScheduledInterrupt.Interrupt(
            () =>
            {
                settings = config.Read();
                return settings.Enabled
                    ? plan.NextDue(settings.Since, settings.Time, settings.LastRun)
                    : DateTime.MaxValue;
            },
            stopped => RunScheduledGroup(runtime, project, restore, settings, stopped, ct),
            _ => { },
            ShouldRun: _ =>
            {
                var loaded = ReadScheduledGroup(settings.Group);
                var reason = ScheduledGroupRule.SkipReason(settings.Group, loaded?.Name, HasEnabledItems(loaded),
                    restore.Group, plan.Remaining);
                if (reason == ScheduledGroupSkip.None) return true;
                config.MarkHandled(settings, DateTime.Today);
                ReportScheduledGroupSkip(settings.Group, reason);
                return false;
            },
            OnStuck: () => FailureReport.Report(_logger,
                $"그룹을 끼워 넣을 시각이 되었지만 '{project.Name}' 작업이 멈추지 않습니다. 게임을 확인해 주세요."));
    }

    // 한국어판: 그룹 파일을 읽고 원래 게임 상태를 기억한 뒤 원본 그룹 실행과 알림을 사용한다.
    private async Task RunScheduledGroup(GameRuntime runtime, ScriptGroupProject original, RestorePoint restore,
        ScheduledGroupConfig.Settings settings, bool stopped, CancellationToken ct)
    {
        var config = ScheduledGroupConfig.Instance;
        if (config.Read() != settings) return;
        config.MarkHandled(settings, DateTime.Today);

        var tracker = HomeRunTracker.Instance;
        tracker.SetInserted(settings.Group);
        tracker.SetInterlude($"‘{settings.Group}’ 끼워 실행 준비 중");
        try
        {
            if (stopped) ResetAfterStop();
            var blessing = new BlessingOfTheWelkinMoonTask(runtime);
            await blessing.Start(ct);
            await new GameLanguageSwitch(runtime, ct).MoveToSafePlace(closeGameOnFail: false);
            await blessing.Start(ct);
            ct.ThrowIfCancellationRequested();

            var group = ReadScheduledGroup(settings.Group);
            var reason = ScheduledGroupRule.SkipReason(settings.Group, group?.Name, HasEnabledItems(group), restore.Group, []);
            if (reason != ScheduledGroupSkip.None)
            {
                ReportScheduledGroupSkip(settings.Group, reason);
                return;
            }

            if (!await ReadStateForScheduledGroup(runtime, original, group!, restore, ct)) return;
            _insertedGroup.Value = new InsertedGroup(group!, restore);
            try
            {
                await RunMulti(runtime, group!.Projects, group.Name, ct);
            }
            catch (System.Exception e) when (e is not (NormalEndException or OperationCanceledException) && !ct.IsCancellationRequested)
            {
                // 한국어판: 원본이 작업별로 처리하지 못한 그룹 로드 오류도 알리고 상태는 복원한다.
                FailureReport.Report(_logger, $"‘{group!.Name}’ 그룹을 실행하지 못했습니다: {e.Message}");
            }
            ct.ThrowIfCancellationRequested();
            await RestoreGameState(runtime, original, restore, ct);
            await blessing.Start(ct);
            ResetAfterStop(); // 한국어판: 끼운 그룹이 남긴 트리거와 전투 상태를 비우고 멈춘 작업을 다시 시작한다
        }
        catch (NormalEndException e) when (!ct.IsCancellationRequested)
        {
            tracker.GroupStopped(e.Message);
            throw;
        }
        finally
        {
            _insertedGroup.Value = null;
            tracker.SetInserted("");
            tracker.SetInterlude(null);
        }
    }

    // 한국어판: 그룹이 바꾸는 상태만 읽는다. 하나라도 확인하지 못하면 변경을 시작하지 않는다.
    private async Task<bool> ReadStateForScheduledGroup(GameRuntime runtime, ScriptGroupProject original, ScriptGroup group,
        RestorePoint restore, CancellationToken ct)
    {
        var enabled = group.Projects.Where(project => project.Status == "Enabled").ToList();
        string? language = null;
        PartyToRestore? party = null;
        if (enabled.Any(project => project.FolderName == "GameLanguageSwitch"))
        {
            language = await new GameLanguageSwitch(runtime, ct).ReadCurrentLanguage();
            if (language == null)
            {
                FailureReport.Report(_logger, $"현재 게임 언어를 확인하지 못해 ‘{group.Name}’ 그룹을 끼워 넣지 않습니다.");
                return false;
            }
        }

        if (enabled.Any(project => project.FolderName == "PartySwitch"))
        {
            var names = await new PartySwitch(runtime, ct).ReadCurrentNames();
            if (names.Count == 0)
            {
                FailureReport.Report(_logger, $"현재 파티를 확인하지 못해 ‘{group.Name}’ 그룹을 끼워 넣지 않습니다.");
                return false;
            }

            var configured = original.GroupInfo!.Projects.Take(restore.Index).Reverse()
                .Where(project => project.Status == "Enabled" && project.FolderName == "PartySwitch")
                .Select(ConfiguredPartyName)
                .FirstOrDefault(name => name != null && PartyNameMatcher.Matches(PartyNameMatcher.Normalize(name), names));
            party = new PartyToRestore(configured ?? names[0], FromOcr: configured == null);
        }

        ct.ThrowIfCancellationRequested();
        restore.Language = language;
        restore.Party = party;
        return true;
    }

    // 한국어판: 파티 전환 스크립트가 사용하는 설정 이름.
    private static string? ConfiguredPartyName(ScriptGroupProject project) =>
        project.JsScriptSettingsObject is IDictionary<string, object?> settings && settings.TryGetValue("partyName", out var name)
            ? name as string : null;

    private static bool HasEnabledItems(ScriptGroup? group) => group?.Projects.Any(project => project.Status == "Enabled") == true;

    // 한국어판: 화면이나 다른 프로세스의 그룹 목록 대신 실행하는 쪽의 파일을 읽는다.
    private ScriptGroup? ReadScheduledGroup(string group)
    {
        if (string.IsNullOrWhiteSpace(group) || group.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        try
        {
            var path = Path.Combine(Global.Absolute(@"User\ScriptGroup"), group + ".json");
            return ScriptGroup.FromJson(File.ReadAllText(path));
        }
        catch (System.Exception e)
        {
            _logger.LogDebug(e, "끼울 그룹 ‘{Group}’의 파일을 읽지 못했습니다", group);
            return null;
        }
    }

    // 한국어판: 없는 그룹과 빈 그룹은 사용자에게 알리고, 원래 순서에 남은 그룹은 로그만 남긴다.
    private void ReportScheduledGroupSkip(string group, ScheduledGroupSkip reason)
    {
        switch (reason)
        {
            case ScheduledGroupSkip.Missing:
                FailureReport.Report(_logger, $"끼워 실행할 그룹 ‘{group}’을 찾지 못했습니다. 홈에서 그룹을 다시 골라 주세요.");
                break;
            case ScheduledGroupSkip.NoEnabledItems:
                FailureReport.Report(_logger, $"‘{group}’ 그룹에 켜진 작업이 없어 끼워 실행하지 않습니다.");
                break;
            case ScheduledGroupSkip.Current:
                _logger.LogInformation("‘{Group}’ 그룹이 실행 중이라 끼워 실행하지 않습니다", group);
                break;
            case ScheduledGroupSkip.Remaining:
                _logger.LogInformation("‘{Group}’ 그룹이 실행 순서에 남아 있어 끼워 실행하지 않습니다", group);
                break;
        }
    }
}

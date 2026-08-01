using ElevenMTB.WinAudioSwitcher.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed class ProcessMuteOrchestrator
{
    private readonly CoreAudioSessionService sessionService;
    private readonly AppLogger logger;
    private readonly SemaphoreSlim audioOperationLock;
    private readonly Dictionary<string, MuteLease> leases =
        new(StringComparer.OrdinalIgnoreCase);

    public ProcessMuteOrchestrator(
        CoreAudioSessionService sessionService,
        AppLogger logger,
        SemaphoreSlim audioOperationLock)
    {
        this.sessionService = sessionService;
        this.logger = logger;
        this.audioOperationLock = audioOperationLock;
    }

    public async Task<ProcessMuteResult> ToggleAsync(
        ProcessMuteBinding binding,
        CancellationToken cancellationToken = default)
    {
        await audioOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(
                () => ToggleCore(binding),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            audioOperationLock.Release();
        }
    }

    public async Task RestoreAllAsync(
        bool respectRestoreOnExit = true,
        CancellationToken cancellationToken = default)
    {
        await audioOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await Task.Run(
                () => RestoreAllCore(respectRestoreOnExit),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            audioOperationLock.Release();
        }
    }

    private ProcessMuteResult ToggleCore(ProcessMuteBinding binding)
    {
        var pathKey = ExecutablePath.Normalize(binding.ExecutablePath);
        return leases.ContainsKey(pathKey)
            ? RestoreCore(pathKey, binding.Name)
            : MuteCore(pathKey, binding);
    }

    private ProcessMuteResult MuteCore(
        string pathKey,
        ProcessMuteBinding binding)
    {
        var allSessions = sessionService.EnumerateSessions();
        try
        {
            var targets = allSessions
                .Where(session => session.ExecutablePath is not null &&
                    string.Equals(
                        ExecutablePath.Normalize(session.ExecutablePath),
                        pathKey,
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (targets.Count == 0)
            {
                var message = $"未发现正在使用音频的目标程序：{binding.ExecutablePath}";
                logger.Warning($"应用静音“{binding.Name}”未执行：{message}");
                return new ProcessMuteResult(false, false, message);
            }

            var snapshots = targets.Select(session => new SessionSnapshot(
                session.SessionKey,
                session.Volume,
                session.Mute)).ToList();
            var changed = new List<(AudioSessionHandle Session, SessionSnapshot Snapshot)>();

            try
            {
                foreach (var pair in targets.Zip(snapshots))
                {
                    pair.First.Mute = true;
                    if (!pair.First.Mute)
                    {
                        throw new InvalidOperationException("静音状态读回验证失败。");
                    }

                    changed.Add((pair.First, pair.Second));
                }
            }
            catch (Exception exception)
            {
                RollBack(changed);
                logger.Error($"应用静音“{binding.Name}”失败，已尝试回滚。", exception);
                return new ProcessMuteResult(
                    false,
                    false,
                    $"静音失败：{exception.Message}",
                    Error: exception);
            }

            leases[pathKey] = new MuteLease(
                binding.Name,
                binding.RestoreOnExit,
                snapshots);
            logger.Information(
                $"应用静音“{binding.Name}”成功；会话数量={targets.Count}；路径=\"{binding.ExecutablePath}\"。");
            return new ProcessMuteResult(
                true,
                true,
                $"已静音 {targets.Count} 个音频会话。再次按快捷键可恢复原音量。",
                targets.Count);
        }
        finally
        {
            DisposeAll(allSessions);
        }
    }

    private ProcessMuteResult RestoreCore(string pathKey, string bindingName)
    {
        var lease = leases[pathKey];
        var allSessions = sessionService.EnumerateSessions();
        try
        {
            var current = allSessions
                .GroupBy(session => session.SessionKey, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var failed = new List<SessionSnapshot>();
            var restored = 0;
            var disappeared = 0;

            foreach (var snapshot in lease.Snapshots)
            {
                if (!current.TryGetValue(snapshot.SessionKey, out var session))
                {
                    disappeared++;
                    continue;
                }

                try
                {
                    session.Volume = snapshot.Volume;
                    session.Mute = snapshot.Mute;
                    restored++;
                }
                catch (Exception exception)
                {
                    failed.Add(snapshot);
                    logger.Error(
                        $"恢复应用“{bindingName}”的会话音量失败；会话=\"{snapshot.SessionKey}\"。",
                        exception);
                }
            }

            if (failed.Count > 0)
            {
                leases[pathKey] = lease with { Snapshots = failed };
                return new ProcessMuteResult(
                    false,
                    true,
                    $"已恢复 {restored} 个会话，{failed.Count} 个失败；再次按快捷键可重试。",
                    restored);
            }

            leases.Remove(pathKey);
            logger.Information(
                $"应用音量“{bindingName}”恢复成功；恢复={restored}；已结束={disappeared}。");
            return new ProcessMuteResult(
                true,
                false,
                disappeared == 0
                    ? $"已恢复 {restored} 个音频会话的原音量。"
                    : $"已恢复 {restored} 个音频会话；另有 {disappeared} 个原会话已结束。",
                restored);
        }
        finally
        {
            DisposeAll(allSessions);
        }
    }

    private void RestoreAllCore(bool respectRestoreOnExit)
    {
        foreach (var pathKey in leases
                     .Where(pair => !respectRestoreOnExit || pair.Value.RestoreOnExit)
                     .Select(pair => pair.Key)
                     .ToArray())
        {
            _ = RestoreCore(pathKey, leases[pathKey].Name);
        }
    }

    private void RollBack(
        IEnumerable<(AudioSessionHandle Session, SessionSnapshot Snapshot)> changed)
    {
        foreach (var (session, snapshot) in changed.Reverse())
        {
            try
            {
                session.Volume = snapshot.Volume;
                session.Mute = snapshot.Mute;
            }
            catch (Exception exception)
            {
                logger.Error("静音失败后的音量回滚失败。", exception);
            }
        }
    }

    private static void DisposeAll(IEnumerable<AudioSessionHandle> sessions)
    {
        foreach (var session in sessions)
        {
            session.Dispose();
        }
    }

    private sealed record SessionSnapshot(
        string SessionKey,
        float Volume,
        bool Mute);

    private sealed record MuteLease(
        string Name,
        bool RestoreOnExit,
        IReadOnlyList<SessionSnapshot> Snapshots);
}

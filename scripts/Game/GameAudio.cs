using Godot;

namespace NewKOF.Game;

/// <summary>BGM/SFX buses and one-shot sound playback. UI events only; never affects simulation.</summary>
public sealed partial class GameAudio : Node
{
    private AudioStreamPlayer? _bgm;
    private string? _bgmPath;
    private bool _bgmLoop;
    private readonly List<AudioStreamPlayer> _sfx = new();
    private readonly Dictionary<(int Seat, int Channel), AudioStreamPlayer> _channels = new();
    private static readonly Dictionary<string, AudioStream?> Streams = new(StringComparer.Ordinal);

    private static AudioStream? LoadStream(string path)
    {
        if (ExternalResources.IsExternal(path)) return ExternalResources.Stream(path);
        if (Streams.TryGetValue(path, out AudioStream? cached))
            return cached;
        long perfLoad = PerfProbe.Begin();
        AudioStream? stream = ResourceLoader.Exists(path) ? ResourceLoader.Load<AudioStream>(path) : null;
        PerfProbe.End("audio-stream-load", perfLoad, $"path={path}");
        Streams[path] = stream;
        return stream;
    }

    public void Initialize()
    {
        EnsureBus("BGM");
        EnsureBus("SFX");
        ApplyVolumes();
        _bgm = new AudioStreamPlayer { Bus = "BGM", ProcessMode = ProcessModeEnum.Always };
        AddChild(_bgm);
    }

    public void ApplyVolumes()
    {
        GameSettings s = GameSettings.Current;
        AudioServer.SetBusVolumeDb(0, LinearToDb(s.MasterVolume / 100f));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("BGM"), LinearToDb(s.BgmVolume / 100f));
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex("SFX"), LinearToDb(s.SfxVolume / 100f));
    }

    private static float LinearToDb(float linear) =>
        linear <= 0.0001f ? -80f : Mathf.LinearToDb(linear);

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
            return;
        int index = AudioServer.BusCount;
        AudioServer.AddBus(index);
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, "Master");
    }

    public void PlayBgm(string path, bool loop = true)
    {
        if (string.IsNullOrEmpty(path))
        {
            StopBgm();
            return;
        }
        if (_bgmPath == path && _bgmLoop == loop && _bgm?.Playing == true)
            return;
        if (_bgm is null)
        {
            _bgm = new AudioStreamPlayer { Bus = "BGM", ProcessMode = ProcessModeEnum.Always };
            AddChild(_bgm);
        }
        AudioStream? stream = LoadStream(path);
        if (stream is null)
        {
            StopBgm();
            return;
        }
        // One data file can back several music slots and a one-shot fighter sample.
        // Loop state belongs to the BGM player and must never leak into SFX playback.
        if (ExternalResources.IsExternal(path))
            stream = (AudioStream)stream.Duplicate();
        if (stream is AudioStreamWav wav)
        {
            wav.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
            wav.LoopBegin = 0;
            wav.LoopEnd = loop ? (int)(wav.GetLength() * wav.MixRate) : 0;
        }
        else if (stream is AudioStreamMP3 mp3)
        {
            mp3.Loop = loop;
        }
        _bgm!.Stream = stream;
        _bgmPath = path;
        _bgmLoop = loop;
        GD.Print($"[Bgm] path={path} loop={loop}");
        _bgm.Play();
    }

    public void StopBgm()
    {
        _bgmPath = null;
        if (_bgm is null)
            return;
        _bgm.Stop();
        _bgm.Stream = null;
    }

    public void Shutdown()
    {
        bool drain = (_bgmPath is not null || _sfx.Count != 0) && DisplayServer.GetName() == "headless";
        StopBgm();
        if (_bgm is not null)
        {
            _bgm.Free();
            _bgm = null;
        }
        foreach (AudioStreamPlayer player in _sfx)
        {
            player.Stop();
            player.Stream = null;
            player.Free();
        }
        _sfx.Clear();
        _channels.Clear();
        // Under --fixed-fps, --quit-after can interrupt the UI drain even after PrepareQuit.
        // Give the headless mixer a real buffer on the first stop, including SFX-only runs.
        if (drain)
        {
            double buffer = AudioServer.GetTimeSinceLastMix() + AudioServer.GetTimeToNextMix();
            OS.DelayMsec((int)Math.Clamp(Math.Ceiling(buffer * 1000) + 5, 10, 300));
        }
    }

    public void Sfx(string path, float volumeDb = 0)
        => StartSfx(path, volumeDb, null);

    public void ChannelSfx(int seat, int channel, string path, float volumeDb = 0)
    {
        if (seat is < 0 or > 1 || channel is < 0 or > 255)
            throw new ArgumentOutOfRangeException(nameof(channel));
        StartSfx(path, volumeDb, (seat, channel));
    }

    private void StartSfx(string path, float volumeDb, (int Seat, int Channel)? key)
    {
        AudioStream? stream = LoadStream(path);
        if (stream is null)
            return;
        if (key is { } oldKey && _channels.Remove(oldKey, out var previous))
        {
            previous.Stop();
            _sfx.Remove(previous);
            previous.QueueFree();
        }
        var player = new AudioStreamPlayer
        {
            Stream = stream,
            VolumeDb = volumeDb,
            Bus = "SFX",
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);
        _sfx.Add(player);
        if (key is { } channelKey) _channels[channelKey] = player;
        player.Finished += () =>
        {
            _sfx.Remove(player);
            if (key is { } finishedKey && _channels.TryGetValue(finishedKey, out var current) && ReferenceEquals(current, player))
                _channels.Remove(finishedKey);
            player.QueueFree();
        };
        player.Play();
    }

    public void Move() => Sfx("res://data/audio/ui/move.wav");
    public void Confirm() => Sfx("res://data/audio/ui/confirm.wav");
    public void Back() => Sfx("res://data/audio/ui/back.wav");
    public void Hit() => Sfx("res://data/audio/battle/hit.wav");
    public void Guard() => Sfx("res://data/audio/battle/guard.wav");
    public void Ko() => Sfx("res://data/audio/battle/ko.wav");
    public void Round() => Sfx("res://data/audio/battle/round.wav");
    public void Fight() => Sfx("res://data/audio/battle/fight.wav");
    public void SuperFlash() => Sfx("res://data/audio/battle/super-flash.wav");
    public void Explosion() => Sfx("res://data/audio/battle/explosion.wav");
}

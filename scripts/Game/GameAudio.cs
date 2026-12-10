using Godot;

namespace NewKOF.Game;

/// <summary>BGM/SFX buses and one-shot sound playback. UI events only; never affects simulation.</summary>
public sealed partial class GameAudio : Node
{
    private AudioStreamPlayer? _bgm;
    private string? _bgmPath;
    private readonly List<AudioStreamPlayer> _sfx = new();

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
        if (string.IsNullOrEmpty(path) || !ResourceLoader.Exists(path))
        {
            StopBgm();
            return;
        }
        if (_bgmPath == path && _bgm?.Playing == true)
            return;
        if (_bgm is null)
        {
            _bgm = new AudioStreamPlayer { Bus = "BGM", ProcessMode = ProcessModeEnum.Always };
            AddChild(_bgm);
        }
        AudioStream? stream = ResourceLoader.Load<AudioStream>(path);
        if (stream is AudioStreamWav wav && loop)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = (int)(wav.GetLength() * wav.MixRate);
        }
        else if (stream is AudioStreamMP3 mp3)
        {
            mp3.Loop = loop;
        }
        _bgm!.Stream = stream;
        _bgmPath = path;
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
    }

    public void Sfx(string path)
    {
        if (!ResourceLoader.Exists(path))
            return;
        var player = new AudioStreamPlayer
        {
            Stream = ResourceLoader.Load<AudioStream>(path),
            Bus = "SFX",
            ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);
        _sfx.Add(player);
        player.Finished += () =>
        {
            _sfx.Remove(player);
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
    public void Voice() => Sfx("res://data/audio/voice/terry-attack.wav");
    public void MaxBurst() => Sfx("res://data/audio/battle/max-burst.wav");
    public void SuperFlash() => Sfx("res://data/audio/battle/super-flash.wav");
    public void Explosion() => Sfx("res://data/audio/battle/explosion.wav");
}

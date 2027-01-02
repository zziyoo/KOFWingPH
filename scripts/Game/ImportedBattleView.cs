using Godot;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

namespace NewKOF.Game;

// Real local match host for verified source programs. The standalone lab is not a game mode.
internal sealed partial class ImportedBattleView : Node2D
{
    private readonly ImportedRosterCatalog.Loaded[] _roles;
    private readonly Dictionary<int, Texture2D>[] _pages = [new(), new()];
    private readonly SourceImportedRoundProgram _program;
    private readonly StageRuntime _stage;
    private readonly InputBindings _bindings;
    private readonly Font _font;
    private readonly Action _exit, _reselect;
    private readonly bool _training;
    private readonly List<double>? _playabilityTimings;
    private bool _framePaused, _stepRequested, _trainingSettings, _trainingInfo=true;
    private int _dummyMode, _trainingSettingIndex;
    private int _startPowerMode;
    private sealed record ReviewFrame(SourceImportedRoundCursor Before, SourceImportedRoundInput Input, SourceImportedRoundCursor After);
    private readonly List<ReviewFrame> _reviewFrames=[];
    private readonly record struct TrailPose(int Seat,SourceActionElement Element,float X,float Y,int Facing);
    private sealed class SourceTrail
    {
        public int Age,Time,Length,FrameGap,TimeGap;
        public bool IgnoreHitPause;
        public Color Tint;
        public readonly List<TrailPose> Poses=[];
    }
    private readonly SourceTrail?[] _trails=new SourceTrail?[2];
    private SourceImportedRoundCursor? _reviewCursor;
    private int _reviewIndex=-1;
    private string? _reviewError;
    private readonly Action<string> _sound;
    private readonly int _roundSeconds, _roundsToWin, _maxRounds;
    private readonly float _half, _start;
    private readonly int[] _wins = [0,0];
    private readonly HashSet<Key> _keys = [];
    private StageVisualLayer? _stageVisual;
    private SourceImportedRoundCursor _round;
    private int _clock, _roundNumber = 1, _intermission, _pauseIndex;
    private int? _winner;
    private bool _paused, _finished, _debug, _settled;
    private string? _error;
    private float _cameraX;
    private readonly PlayerCameraMotion _cameraMotion=new();
    private float Unit=1f;
    private float Ground=486f;

    internal ImportedBattleView(ImportedRosterCatalog.Loaded left, ImportedRosterCatalog.Loaded right,
        StageRuntime stage, InputBindings bindings, Font font, int seconds, int rounds, int maxRounds,
        Action exit, Action reselect, Action<string> sound, bool training=false,bool measurePlayability=false)
    {
        _roles = [left,right]; _stage=stage; _bindings=bindings; _font=font; _exit=exit; _reselect=reselect; _sound=sound; _training=training;
        _playabilityTimings=measurePlayability?new():null;
        _roundSeconds=Math.Max(1,seconds); _roundsToWin=Math.Max(1,rounds); _maxRounds=Math.Max(maxRounds,2*_roundsToWin-1);
        _half=Math.Max(80f,Math.Min((float)Math.Abs(stage.Definition.MinX.ToDouble()),(float)Math.Abs(stage.Definition.MaxX.ToDouble())));
        _start=Math.Min(_half-10,stage.StartHalfDistance);
        _program=new(left.Program,right.Program,new(-_half,_half));
        _round=_program.Begin(-_start,_start,1); _clock=_roundSeconds*60;
        for(int i=0;i<2;i++)
            foreach(var (page,bytes) in _roles[i].Atlases)
            {
                using var image=new Image();
                if(image.LoadPngFromBuffer(bytes.ToArray())!=Error.Ok||image.IsEmpty())
                    throw new InvalidDataException("Invalid verified source atlas.");
                _pages[i][page]=ImageTexture.CreateFromImage(image);
            }
    }

    public override void _Ready()
    {
        TextureFilter=TextureFilterEnum.Nearest;
        _stageVisual=new StageVisualLayer { Name="StageVisual", ZIndex=-20, Scale=new(Unit,Unit) };
        AddChild(_stageVisual); _stageVisual.Initialize(_stage); UpdateStage(0);
    }

    internal (int Frame,float X,bool Blocked) Probe()=> (_round.Left.Action.Frame,_round.Left.Action.X,_error!=null);
    internal int PaidContacts=>_round.Continuity?.Paid.Count??0;
    internal (int Frame,float Y,float Unit,float Ground,float Camera,bool Blocked) PlayabilityProbe()=>
        (_round.Left.Action.Frame,_round.Left.Action.Y,Unit,Ground,_cameraX,_error!=null);
    internal (double Median,double P95,int Samples) PlayabilityTiming()
    {
        var sorted=(_playabilityTimings??[]).Skip(16).Order().ToArray();
        return sorted.Length==0?(0,0,0):(sorted[sorted.Length/2],sorted[(int)(.95*(sorted.Length-1))],sorted.Length);
    }
    internal bool StageReady=>_stageVisual!=null&&!_stageVisual.HasMissingTexture;
    internal bool IsPaused=>_paused;
    internal bool IsTraining=>_training;
    internal bool FramePaused=>_framePaused;
    internal bool TrainingSettingsOpen=>_trainingSettings;
    internal int DummyMode=>_dummyMode;
    internal bool CanUseFullPower=>_roles.All(r=>!r.Program.HasUncompiledRootPowerWrites);
    internal bool PracticePowerPreset=>_round.Left.Action.Power==InitialPower(0)&&_round.Right.Action.Power==InitialPower(1);
    private int InitialPower(int seat)=>!_training?0:_startPowerMode switch
    {
        1=>Math.Min(1000,_roles[seat].Program.Actions.Profile.PowerMax),
        2=>_roles[seat].Program.Actions.Profile.PowerMax,
        _=>0
    };
    internal (int Frame,string StateType,int Clock,int ReviewCount,int ReviewIndex,int DisplayFrame,bool ReviewVerified) PracticeProbe()=>
        (_round.Left.Action.Frame,_round.Right.Action.Execution.StateType,_clock,_reviewFrames.Count,_reviewIndex,
            (_reviewCursor??_round).Left.Action.Frame,_reviewCursor!=null&&_reviewError==null);
    private string FighterName(int i)=> L10n.Chinese?_roles[i].Entry.DisplayNameZh:_roles[i].Entry.DisplayName;
    private string T(string zh,string en)=>L10n.Chinese?zh:en;
    private void Exit()=>Callable.From(_exit).CallDeferred();

    private void RestartMatch()
    {
        Array.Clear(_wins);_roundNumber=1;_finished=false;_paused=false;_error=null;_trainingSettings=false;_framePaused=false;_stepRequested=false;NewRound();
    }
    private void NewRound()
    {
        _round=_program.Begin(-_start,_start,_roundNumber,
            InitialPower(0),InitialPower(1));_clock=_roundSeconds*60;
        _winner=null;_intermission=0;_settled=false;_keys.Clear();_cameraX=0;_cameraMotion.Reset();
        _reviewFrames.Clear();_reviewCursor=null;_reviewIndex=-1;_reviewError=null;Array.Clear(_trails);
    }

    public override void _Input(InputEvent ev)
    {
        if(ev is InputEventJoypadButton pad)
        {
            if(!pad.Pressed||Enumerable.Range(0,2).All(seat=>_bindings.PadIndex(seat)!=pad.Device))return;
            if(_training&&_reviewIndex>=0)
            {
                if(_bindings.MatchesPad(MenuAction.Pause,pad.ButtonIndex))CloseReview();
                else if(pad.ButtonIndex==JoyButton.DpadLeft)SeekReview(_reviewIndex-1);
                else if(pad.ButtonIndex==JoyButton.DpadRight)SeekReview(_reviewIndex+1);
                return;
            }
            if(_bindings.MatchesPad(MenuAction.Pause,pad.ButtonIndex))HandleMenu(Key.Escape);
            else if(_paused||_finished||_error!=null)
            {
                if(pad.ButtonIndex==JoyButton.DpadUp)HandleMenu(Key.Up);
                else if(pad.ButtonIndex==JoyButton.DpadLeft)HandleMenu(Key.Left);
                else if(pad.ButtonIndex==JoyButton.DpadRight)HandleMenu(Key.Right);
                else if(pad.ButtonIndex==JoyButton.DpadDown)HandleMenu(Key.Down);
                else if(_bindings.MatchesPad(MenuAction.Confirm,pad.ButtonIndex))HandleMenu(Key.Enter);
            }
            return;
        }
        if(ev is not InputEventKey k)return;
        Key key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
        if(!k.Pressed){_keys.Remove(key);return;}
        if(k.Echo)return;
        if(_training&&_reviewIndex>=0)
        {
            if(key is Key.Escape or Key.F12){CloseReview();return;}
            if(key is Key.Left or Key.Right or Key.F10 or Key.Home or Key.End or Key.Pageup or Key.Pagedown)
            {
                int next=key switch {Key.Left=>_reviewIndex-1,Key.Right or Key.F10=>_reviewIndex+1,Key.Home=>0,Key.End=>_reviewFrames.Count-1,
                    Key.Pageup=>FindContact(-1),_=>FindContact(1)};
                SeekReview(next);GetViewport().SetInputAsHandled();return;
            }
            return;
        }
        if(HandleMenu(key))return;
        if(_training&&!_bindings.IsBound(key))
        {
            if(key==Key.F12&&_reviewFrames.Count!=0){_keys.Clear();SeekReview(_reviewFrames.Count-1);GetViewport().SetInputAsHandled();return;}
            if(key==Key.F3){_framePaused=!_framePaused;_stepRequested=false;QueueRedraw();GetViewport().SetInputAsHandled();return;}
            if(key==Key.F10){_framePaused=true;_stepRequested=true;GetViewport().SetInputAsHandled();return;}
            if(key==Key.F5){_trainingInfo=!_trainingInfo;QueueRedraw();GetViewport().SetInputAsHandled();return;}
        }
        if(key==Key.Ctrl){_debug=!_debug;QueueRedraw();return;}
        _keys.Add(key);
    }
    private int FindContact(int direction)
    {
        for(int i=_reviewIndex+direction;i>=0&&i<_reviewFrames.Count;i+=direction)
        {
            var f=_reviewFrames[i];
            if((f.After.Continuity?.Paid.Count??0)>(f.Before.Continuity?.Paid.Count??0))return i;
        }
        return _reviewIndex;
    }
    private void SeekReview(int index)
    {
        if(_reviewFrames.Count==0)return;
        _reviewIndex=Math.Clamp(index,0,_reviewFrames.Count-1);_reviewCursor=null;_reviewError=null;
        try
        {
            var f=_reviewFrames[_reviewIndex];
            var restored=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(f.Before));
            var replayed=_program.StepMeteredCombat(restored,f.Input);
            if(replayed.Status!=SourceImportedRoundStatus.Advanced||
                !SourceImportedRoundCheckpoint.Capture(replayed.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(f.After)))
                throw new InvalidDataException("Source replay checkpoint mismatch.");
            _reviewCursor=replayed.After;
            UpdateStage(0,_reviewCursor);
        }
        catch(Exception e){_reviewError=e.Message;GD.PushWarning("[ImportedPracticeReview] "+e.Message);}
        QueueRedraw();
    }
    private void CloseReview()
    {
        _reviewIndex=-1;_reviewCursor=null;_reviewError=null;_keys.Clear();UpdateStage(0);QueueRedraw();
        GetViewport().SetInputAsHandled();
    }
    private bool HandleMenu(Key key)
    {
        if(_bindings.Matches(MenuAction.Pause,key)||key==Key.Escape)
        {
            _keys.Clear();
            if(_trainingSettings){_trainingSettings=false;_pauseIndex=1;QueueRedraw();GetViewport().SetInputAsHandled();return true;}
            if(_finished||_error!=null){Exit();return true;}
            _paused=!_paused;_pauseIndex=0;QueueRedraw();GetViewport().SetInputAsHandled();return true;
        }
        if(_finished||_error!=null||_paused)
        {
            if(_trainingSettings)
            {
                if(key is Key.Up or Key.W)_trainingSettingIndex=(_trainingSettingIndex+2)%3;
                if(key is Key.Down or Key.S)_trainingSettingIndex=(_trainingSettingIndex+1)%3;
                if(key is Key.Left or Key.A or Key.Right or Key.D)
                {
                    int delta=key is Key.Left or Key.A?-1:1;
                    if(_trainingSettingIndex==0)_dummyMode=(_dummyMode+delta+5)%5;
                    else if(_trainingSettingIndex==1){int options=CanUseFullPower?3:2;_startPowerMode=(_startPowerMode+delta+options)%options;}
                    else if(_trainingSettingIndex==2)_trainingInfo=!_trainingInfo;
                }
                if(key==Key.Enter||_bindings.Matches(MenuAction.Confirm,key)){_trainingSettings=false;_pauseIndex=1;}
                QueueRedraw();GetViewport().SetInputAsHandled();return true;
            }
            int count=_training&&!_finished&&_error==null?5:3;
            if(key is Key.Up or Key.W)_pauseIndex=(_pauseIndex+count-1)%count;
            if(key is Key.Down or Key.S)_pauseIndex=(_pauseIndex+1)%count;
            if(key==Key.Enter||_bindings.Matches(MenuAction.Confirm,key))
            {
                if(_finished||_error!=null){if(_pauseIndex==2)Exit();else RestartMatch();}
                else if(_pauseIndex==0)_paused=false;
                else if(_training)
                {
                    if(_pauseIndex==1){_trainingSettings=true;_trainingSettingIndex=0;}
                    else if(_pauseIndex==2)RestartMatch();
                    else if(_pauseIndex==3)Callable.From(_reselect).CallDeferred();
                    else Exit();
                }
                else if(_pauseIndex==1)RestartMatch();
                else Exit();
            }
            QueueRedraw();GetViewport().SetInputAsHandled();return true;
        }
        return false;
    }
    public override void _Notification(int what){if(what==NotificationApplicationFocusOut)_keys.Clear();}
    private bool Held(int seat,FightAction action)
    {
        if(_bindings.Device(seat)==PlayerDevice.Keyboard)
            return _bindings.Keys(seat,action).Any(_keys.Contains);
        int pad=_bindings.PadIndex(seat);
        if(pad<0)return false;
        if(_bindings.PadButtons(seat,action).Any(b=>Input.IsJoyButtonPressed(pad,b)))return true;
        float x=Input.GetJoyAxis(pad,JoyAxis.LeftX),y=Input.GetJoyAxis(pad,JoyAxis.LeftY),d=_bindings.PadDeadzone;
        return action switch { FightAction.Left=>x<-d,FightAction.Right=>x>d,FightAction.Up=>y<-d,FightAction.Down=>y>d,_=>false };
    }
    private SourceCommandKeys Read(int seat)
    {
        SourceCommandKeys keys=0;
        if(Held(seat,FightAction.Left)!=Held(seat,FightAction.Right))
            keys|=Held(seat,FightAction.Left)?SourceCommandKeys.Left:SourceCommandKeys.Right;
        if(Held(seat,FightAction.Up)!=Held(seat,FightAction.Down))
            keys|=Held(seat,FightAction.Up)?SourceCommandKeys.Up:SourceCommandKeys.Down;
        if(Held(seat,FightAction.LightPunch))keys|=SourceCommandKeys.A;
        if(Held(seat,FightAction.HeavyPunch))keys|=SourceCommandKeys.B;
        if(Held(seat,FightAction.LightKick))keys|=SourceCommandKeys.X;
        if(Held(seat,FightAction.HeavyKick))keys|=SourceCommandKeys.Y;
        if(Held(seat,FightAction.Avoid))keys|=SourceCommandKeys.C;
        if(Held(seat,FightAction.Blowback))keys|=SourceCommandKeys.Z;
        if(Held(seat,FightAction.MaxActivate))keys|=SourceCommandKeys.A|SourceCommandKeys.B|SourceCommandKeys.X;
        if(Held(seat,FightAction.Taunt))keys|=SourceCommandKeys.Start;
        return keys;
    }
    private string DummyName()=>_dummyMode switch {
        0=>T("站立","Stand"),1=>T("下蹲","Crouch"),2=>T("站防输入","Stand guard input"),
        3=>T("蹲防输入","Crouch guard input"),_=>T("P2 手动","P2 manual")};
    private SourceCommandKeys ReadDummy()
    {
        if(!_training||_dummyMode==4)return Read(1);
        var keys=_dummyMode is 1 or 3?SourceCommandKeys.Down:SourceCommandKeys.None;
        // Actual source back input only while an attack/projectile is live.
        // The native ground guard check remains authoritative; don't inject a guard state.
        if(_dummyMode is 2 or 3&&(_round.Left.Action.Execution.MoveType=="A"||
            (_round.Projectiles?.Instances.Any(p=>p.DefinitionSeat==0)??false)))
            keys|=_round.Right.Action.Facing==1?SourceCommandKeys.Left:SourceCommandKeys.Right;
        return keys;
    }
    private float Health(int i)=>_round.Continuity?.Life(i)??_roles[i].Program.Actions.Profile.Life;
    private float HealthRatio(int i)=>Math.Clamp(Health(i)/Math.Max(1,_roles[i].Program.Actions.Profile.Life),0,1);
    private void FinishRound(int? winner)
    {
        _winner=winner;_settled=true;_intermission=90;
        if(winner is int w)_wins[w]++;
        _finished=_wins.Any(w=>w>=_roundsToWin)||_roundNumber>=_maxRounds;
        _sound("res://data/audio/battle/ko.wav");
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_paused||_error!=null||_reviewIndex>=0||(_training&&_framePaused&&!_stepRequested))return;
        _stepRequested=false;
        if(_settled)
        {
            if(!_finished&&--_intermission<=0){if(!_training)_roundNumber++;NewRound();}
            QueueRedraw();return;
        }
        try
        {
            var prior=_round.Continuity?.Paid.Count??0;
            var before=_round;
            var input=new SourceImportedRoundInput(_round.Left.Action.Frame,Read(0),ReadDummy());
            long start=_playabilityTimings!=null?System.Diagnostics.Stopwatch.GetTimestamp():0;
            var step=_program.StepMeteredCombat(before,input);
            if(_playabilityTimings!=null)_playabilityTimings.Add(System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if(step.Status!=SourceImportedRoundStatus.Advanced)
                throw new InvalidOperationException(step.Status+": "+step.Reason);
            _round=step.After;
            AdvanceTrails(before,step);
            if(_training)
            {
                _reviewFrames.Add(new(before,input,_round));
                if(_reviewFrames.Count>600)_reviewFrames.RemoveAt(0);
            }
            if(_round.Continuity is {} ledger&&ledger.Paid.Count>prior)
                _sound(ledger.Paid.Last().Receipt.Guarded?"res://data/audio/battle/guard.wav":"res://data/audio/battle/hit.wav");
            if(_round.WinnerSeat is int winner)
            {
                if(_training){_winner=winner;_settled=true;_intermission=60;}
                else FinishRound(winner);
            }
            else if(!_training&&--_clock<=0)
            {
                float diff=HealthRatio(0)-HealthRatio(1);
                FinishRound(Math.Abs(diff)<0.00001f?null:diff>0?0:1);
            }
            UpdateStage(delta);
        }
        catch(Exception e){_error=e.Message;GD.PushError("[ImportedMatch] "+e);}
        QueueRedraw();
    }
    private void AdvanceTrails(SourceImportedRoundCursor before,SourceImportedRoundStep step)
    {
        foreach(var cue in step.ReactionVisuals??[])
        {
            if(cue.Seat is <0 or >1||cue.HelperInstanceId!=null||cue.Effect.Kind is not ("afterimage" or "afterimagetime"))continue;
            var fields=cue.Effect.Values;
            int ReadInt(string k,int fallback)=>fields.TryGetValue(k,out var v)?v.AsInt:fallback;
            if(cue.Effect.Kind=="afterimagetime")
            {
                int requested=ReadInt("time",0);
                if(requested is 0 or 1)_trails[cue.Seat]=null;
                else if(_trails[cue.Seat] is {} old){old.Time=requested;old.Age=0;}
                continue;
            }
            int time=ReadInt("time",0);
            if(time is 0 or 1){_trails[cue.Seat]=null;continue;}
            float Tint(string component)=>Math.Clamp((ReadInt("palcontrast"+component,256)+ReadInt("palbright"+component,0))/256f,0,1.4f);
            _trails[cue.Seat]=new(){Time=time,Length=ReadInt("length",20),FrameGap=ReadInt("framegap",4),TimeGap=ReadInt("timegap",1),
                IgnoreHitPause=ReadInt("ignorehitpause",0)!=0,Tint=new(Tint(""),Tint(".2"),Tint(".3"),.55f)};
        }
        for(int seat=0;seat<2;seat++)
        {
            if(_trails[seat] is not {} trail)continue;
            var prev=(seat==0?before.Left:before.Right).Action;
            var current=(seat==0?step.After.Left:step.After.Right).Action;
            bool advanced=current.State!=prev.State||current.Time!=prev.Time||current.AirTime!=prev.AirTime;
            if(!advanced&&!trail.IgnoreHitPause)continue;
            if(trail.Time>=0&&trail.Age>=trail.TimeGap*trail.Length+trail.Time-1){_trails[seat]=null;continue;}
            if(trail.Age++%trail.TimeGap!=0)continue;
            var bank=_roles[seat].Program.Actions;
            var element=bank.ReadCursorAir(current,_roles[1-seat].Program.Actions).Pose.Frame;
            int owner=current.BorrowedAnimation is {} b&&b.Owner!=bank.Identity?1-seat:seat;
            trail.Poses.Add(new(owner,element,current.X,current.Y,current.Facing));
            if(trail.Poses.Count>trail.Length)trail.Poses.RemoveAt(0);
        }
    }
    private void DrawTrails()
    {
        if(_reviewCursor!=null)return;
        foreach(var trail in _trails)
        {
            if(trail==null)continue;
            // Draw oldest first. Use authored sample spacing and length. Texture
            // modulation is the current renderer's approximation of palette FX.
            for(int i=(trail.Poses.Count-1)/trail.FrameGap;i>=1;i--)
            {
                var p=trail.Poses[trail.Poses.Count-1-i*trail.FrameGap];
                var tint=trail.Tint;tint.A*=Math.Max(.2f,1f-(i-1)*.2f);
                Pose(p.Seat,p.Element,Screen(p.X,p.Y),p.Facing,tint:tint);
            }
        }
    }
    private void UpdateStage(double delta,SourceImportedRoundCursor? cursor=null)
    {
        if(_stageVisual==null)return;
        var shown=cursor??_round;
        var lens=_cameraMotion.ResolveImportedFrame(-_half,_half,_stage.CameraMinX-StageRuntime.WorldCenterX,
            _stage.CameraMaxX-StageRuntime.WorldCenterX,shown.Left.Action.X,shown.Right.Action.X,
            _stage.StageId!="interactive-training",delta,960,540,snap:delta==0);
        Unit=(float)lens.Unit;Ground=(float)lens.Ground;_cameraX=(float)lens.CenterX;
        _stageVisual.Scale=new(Unit,Unit);
        _stageVisual.Position=new(480-(StageRuntime.WorldCenterX+_cameraX)*Unit,Ground-StageRuntime.WorldGroundY*Unit);
        float zoom=Unit*GlobalTransform.X.Length();
        double outputScale=GetViewport().GetFinalTransform().X.Length();
        _stageVisual.SetCamera(new(StageRuntime.WorldCenterX+_cameraX,StageRuntime.WorldGroundY-(Ground-270)/Unit),zoom*outputScale,zoom);
        if(_stage.Scene3D!=null){_stageVisual.SetContact(0,shown.Left.Action.X,-shown.Left.Action.Y);_stageVisual.SetContact(1,shown.Right.Action.X,-shown.Right.Action.Y);}
        _stageVisual.Advance(delta,false);
    }
    private Vector2 Screen(float x,float y)=>new(480+(x-_cameraX)*Unit,Ground+y*Unit);
    private void Pose(int seat,SourceActionElement a,Vector2 origin,int facing,float scaleX=1,float scaleY=1,Color? tint=null)
    {
        if(a.Group<0||a.Image<0||!_roles[seat].Sprites.TryGetValue((a.Group,a.Image),out var s))return;
        float fx=facing*(a.Flip.Contains('H',StringComparison.OrdinalIgnoreCase)?-1:1);
        float fy=a.Flip.Contains('V',StringComparison.OrdinalIgnoreCase)?-1:1;
        DrawSetTransform(origin+new Vector2(facing*a.X*Unit*scaleX,a.Y*Unit*scaleY),-a.Appearance.Angle*Mathf.Pi/180,
            new(fx*Unit*a.Appearance.ScaleX*scaleX,fy*Unit*a.Appearance.ScaleY*scaleY));
        DrawTextureRectRegion(_pages[seat][s.Page],new(-s.AxisX,-s.AxisY,s.Width,s.Height),new(s.X,s.Y,s.Width,s.Height),tint??Colors.White);
        DrawSetTransform(Vector2.Zero);
    }
    private void Fighter(int seat,SourceActionCursor actor,bool debug=true)
    {
        var bank=_roles[seat].Program.Actions;
        var a=bank.ReadCursorAir(actor,_roles[1-seat].Program.Actions).Pose.Frame;
        int visual=actor.BorrowedAnimation is {} b&&b.Owner!=bank.Identity?1-seat:seat;
        Pose(visual,a,Screen(actor.X,actor.Y),actor.Facing);
        if(!_debug||!debug)return;
        void Boxes(IReadOnlyList<SourceActionBox>? boxes,Color color)
        {
            foreach(var b in boxes??[])
                DrawRect(new(Screen(actor.X+(actor.Facing==1?b.Left:-b.Right),actor.Y+b.Top),
                    new Vector2((b.Right-b.Left)*Unit,(b.Bottom-b.Top)*Unit)),color,false,1.5f);
        }
        Boxes(a.Hurt,Colors.Cyan);Boxes(a.Attack,Colors.Red);Boxes(a.ThrowAttack,Colors.Magenta);
        Boxes(a.ThrowHurt,Colors.MediumPurple);Boxes(a.Guard,Colors.DodgerBlue);Boxes(a.GuardPoint,Colors.Gold);
        Boxes(a.Reversal,Colors.LimeGreen);Boxes(a.ProjectileCancel,Colors.Orange);
    }
    private void Effect(SourceExplodInstance e)
    {
        if(e.RootVisual is not {} v)return;
        int seat=e.Owner.Seat;int facing=e.Facing==Facing.Right?1:-1;
        var frame=_roles[seat].Program.Actions.ReadAir(e.Animation,e.AnimationTick).Pose.Frame;
        float x=e.FloatAnchor is {} f?f.WorldX(e.OffsetX,e.AnchorFacing):(float)e.X.ToDouble();
        float y=e.FloatAnchor is {} g?-g.WorldY(e.OffsetY):-(float)e.Y.ToDouble();
        Pose(seat,frame,v.Screen?new((v.ScreenRight?840:120)+v.X*Unit,v.Y*Unit):Screen(x,y),facing,v.ScaleX,v.ScaleY);
    }
    public override void _Draw()
    {
        var shown=_reviewCursor??_round;
        foreach(var e in shown.Pair.Explods.Instances.Where(e=>e.RootVisual is {OnTop:false,SpritePriority:<0}))Effect(e);
        DrawTrails();
        Fighter(0,shown.Left.Action);Fighter(1,shown.Right.Action);
        foreach(var h in shown.Pair.Helpers?.Instances??[])Fighter(h.Birth.Seat,h.Cursor,false);
        foreach(var p in shown.Projectiles?.Instances??[])
        {
            var bank=_roles[p.DefinitionSeat].Program.Actions;
            Pose(p.DefinitionSeat,bank.ReadAir(p.Animation,p.Clock).Pose.Frame,Screen(p.X,p.Y),p.Facing,bank.Profile.ScaleX,bank.Profile.ScaleY);
        }
        foreach(var e in shown.Pair.Explods.Instances.Where(e=>e.RootVisual is {} v&&(v.OnTop||v.SpritePriority>=0)))Effect(e);
        for(int i=0;i<2;i++)
        {
            float x=i==0?30:570;
            DrawRect(new(x-3,33,366,24),new Color("#171c25"));
            float hp=Math.Clamp((shown.Continuity?.Life(i)??_roles[i].Program.Actions.Profile.Life)/(float)Math.Max(1,_roles[i].Program.Actions.Profile.Life),0,1);
            DrawRect(new(i==0?x:x+360*(1-hp),36,360*hp,18),new Color("#57da88"));
            DrawString(_font,new(x,27),FighterName(i),fontSize:19,modulate:Colors.White);
            if(!_training)DrawString(_font,new(x,77),new string('●',_wins[i]),fontSize:18,modulate:Colors.Gold);
            var actor=i==0?shown.Left.Action:shown.Right.Action;
            float meter=Math.Clamp(actor.Power/(float)Math.Max(1,actor.PowerMax),0,1);
            DrawRect(new(x,502,360,16),new Color("#171c25"));
            DrawRect(new(x,502,360*meter,16),new Color("#e4b34d"));
            DrawString(_font,new(x,497),$"POWER {actor.Power}",fontSize:14);
            if(shown.Meters?.At(i) is {} m)
            {
                DrawRect(new(x,60,360,4),Colors.DarkSlateGray);
                DrawRect(new(x,60,360*Math.Clamp(m.Guard/(float)Math.Max(1,m.GuardMax),0,1),4),Colors.DodgerBlue);
                DrawRect(new(x,65,360*Math.Clamp(m.Dizzy/(float)Math.Max(1,m.DizzyMax),0,1),4),Colors.Orange);
            }
        }
        DrawString(_font,new(437,53),_training?"∞":Math.Max(0,(_clock+59)/60).ToString("00"),fontSize:35,modulate:Colors.Gold);
        if(_training&&_trainingInfo)
        {
            DrawRect(new(16,84,928,47),new Color(0,0,0,.55f));
            Center($"{T("练习","PRACTICE")}   {T("假人","DUMMY")} {DummyName()}   {T("逻辑帧","FRAME")} {shown.Left.Action.Frame}   {T("命中结算","CONTACTS")} {shown.Continuity?.Paid.Count??0}",102,16,Colors.White);
            Center($"{T("状态","STATE")} {shown.Left.Action.State} / {shown.Right.Action.State}   F3 {(_framePaused?T("继续","RESUME"):T("暂停","PAUSE"))}   F10 {T("单帧","STEP")}   F5 {T("信息","INFO")}   F12 {T("回看","REVIEW")}",123,14,Colors.Gold);
        }
        if(_reviewIndex>=0)
        {
            DrawRect(new(0,435,960,54),new Color(0,0,0,.82f));
            Center(_reviewError!=null?T("回看校验失败","REVIEW VERIFICATION FAILED"):
                $"{T("逐帧回看","FRAME REVIEW")} {_reviewIndex+1}/{_reviewFrames.Count}   {T("逻辑帧","FRAME")} {shown.Left.Action.Frame}   {T("已校验","VERIFIED")}",456,18,_reviewError==null?Colors.Gold:Colors.OrangeRed);
            Center(T("← / → 单帧 | Home / End 首尾 | PgUp / PgDn 命中 | F12 返回","Left / Right step | Home / End ends | PgUp / PgDn contact | F12 back"),477,14,Colors.White);
        }
        if(_settled&&!_finished&&!_training)Center(_winner is int w?$"{FighterName(w)} {T("胜利","WINS")}":T("平局","DRAW"),257,32,Colors.Gold);
        if(_paused||_finished||_error!=null)
        {
            DrawRect(new(0,0,960,540),new Color(0,0,0,.65f));
            Center(_error!=null?T("战斗中断","MATCH INTERRUPTED"):_finished?T("对战结束","MATCH OVER"):T("暂停","PAUSE"),181,38,Colors.Gold);
            if(_error!=null)Center(_error.Length>90?_error[..90]:_error,216,12,Colors.OrangeRed);
            if(_trainingSettings)
            {
                string[] settings=[T("假人：","Dummy: ")+DummyName(),T("重置时气量：","Power on reset: ")+(_startPowerMode switch{1=>"1000",2=>T("满气","Full"),_=>"0"}),T("训练信息：","Training info: ")+(_trainingInfo?T("开","On"):T("关","Off"))];
                for(int i=0;i<settings.Length;i++)Center("◀  "+settings[i]+"  ▶",250+i*38,23,i==_trainingSettingIndex?Colors.Gold:Colors.White);
                Center(T("方向键修改，确认或 Esc 返回","Arrows change; Confirm or Esc back"),400,16,Colors.White);
                if(!CanUseFullPower)Center(T("此角色的旧数据需更新后才可选择满气","Update the older source data to enable full power"),423,14,Colors.Orange);
            }
            else
            {
                string[] items=_training&&!_finished&&_error==null?
                    [L10n.T("pause.resume"),L10n.T("pause.training"),L10n.T("pause.reset"),L10n.T("pause.charSelect"),L10n.T("pause.mainMenu")]:
                    [_finished||_error!=null?T("再战","REMATCH"):T("继续","RESUME"),T("重新开始","RESTART"),T("返回主菜单","MAIN MENU")];
                for(int i=0;i<items.Length;i++)Center(items[i],230+i*39,24,i==_pauseIndex?Colors.Gold:Colors.White);
            }
        }
    }
    private void Center(string s,float y,int size,Color color)
        =>DrawString(_font,new((960-_font.GetStringSize(s,fontSize:size).X)*.5f,y),s,fontSize:size,modulate:color);
}

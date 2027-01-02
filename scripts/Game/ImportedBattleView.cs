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
    private readonly Action _exit;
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
    private const float Unit = 3f;
    private const float Ground = 459f;

    internal ImportedBattleView(ImportedRosterCatalog.Loaded left, ImportedRosterCatalog.Loaded right,
        StageRuntime stage, InputBindings bindings, Font font, int seconds, int rounds, int maxRounds,
        Action exit, Action<string> sound)
    {
        _roles = [left,right]; _stage=stage; _bindings=bindings; _font=font; _exit=exit; _sound=sound;
        _roundSeconds=Math.Max(1,seconds); _roundsToWin=Math.Max(1,rounds); _maxRounds=Math.Max(maxRounds,2*_roundsToWin-1);
        _half=Math.Max(80f,Math.Min((float)Math.Abs(stage.Definition.MinX.ToDouble()),(float)Math.Abs(stage.Definition.MaxX.ToDouble())));
        _start=Math.Min(_half-10,Math.Clamp(stage.StartHalfDistance,30,65));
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
    internal bool StageReady=>_stageVisual!=null&&!_stageVisual.HasMissingTexture;
    internal bool IsPaused=>_paused;
    private string FighterName(int i)=> L10n.Chinese?_roles[i].Entry.DisplayNameZh:_roles[i].Entry.DisplayName;
    private string T(string zh,string en)=>L10n.Chinese?zh:en;
    private void Exit()=>Callable.From(_exit).CallDeferred();

    private void RestartMatch()
    {
        Array.Clear(_wins);_roundNumber=1;_finished=false;_paused=false;_error=null;NewRound();
    }
    private void NewRound()
    {
        _round=_program.Begin(-_start,_start,_roundNumber);_clock=_roundSeconds*60;
        _winner=null;_intermission=0;_settled=false;_keys.Clear();_cameraX=0;
    }

    public override void _Input(InputEvent ev)
    {
        if(ev is InputEventJoypadButton pad)
        {
            if(!pad.Pressed||Enumerable.Range(0,2).All(seat=>_bindings.PadIndex(seat)!=pad.Device))return;
            if(_bindings.MatchesPad(MenuAction.Pause,pad.ButtonIndex))HandleMenu(Key.Escape);
            else if(_paused||_finished||_error!=null)
            {
                if(pad.ButtonIndex==JoyButton.DpadUp)HandleMenu(Key.Up);
                else if(pad.ButtonIndex==JoyButton.DpadDown)HandleMenu(Key.Down);
                else if(_bindings.MatchesPad(MenuAction.Confirm,pad.ButtonIndex))HandleMenu(Key.Enter);
            }
            return;
        }
        if(ev is not InputEventKey k)return;
        Key key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
        if(!k.Pressed){_keys.Remove(key);return;}
        if(k.Echo)return;
        if(HandleMenu(key))return;
        if(key==Key.Ctrl){_debug=!_debug;QueueRedraw();return;}
        _keys.Add(key);
    }
    private bool HandleMenu(Key key)
    {
        if(_bindings.Matches(MenuAction.Pause,key)||key==Key.Escape)
        {
            _keys.Clear();
            if(_finished||_error!=null){Exit();return true;}
            _paused=!_paused;_pauseIndex=0;QueueRedraw();GetViewport().SetInputAsHandled();return true;
        }
        if(_finished||_error!=null||_paused)
        {
            if(key is Key.Up or Key.W)_pauseIndex=(_pauseIndex+2)%3;
            if(key is Key.Down or Key.S)_pauseIndex=(_pauseIndex+1)%3;
            if(key==Key.Enter||_bindings.Matches(MenuAction.Confirm,key))
            {
                if(_finished||_error!=null){if(_pauseIndex==2)Exit();else RestartMatch();}
                else if(_pauseIndex==0)_paused=false;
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
        if(_paused||_error!=null)return;
        if(_settled)
        {
            if(!_finished&&--_intermission<=0){_roundNumber++;NewRound();}
            QueueRedraw();return;
        }
        try
        {
            var prior=_round.Continuity?.Paid.Count??0;
            var step=_program.StepMeteredCombat(_round,new(_round.Left.Action.Frame,Read(0),Read(1)));
            if(step.Status!=SourceImportedRoundStatus.Advanced)
                throw new InvalidOperationException(step.Status+": "+step.Reason);
            _round=step.After;
            if(_round.Continuity is {} ledger&&ledger.Paid.Count>prior)
                _sound(ledger.Paid.Last().Receipt.Guarded?"res://data/audio/battle/guard.wav":"res://data/audio/battle/hit.wav");
            if(_round.WinnerSeat is int winner)FinishRound(winner);
            else if(--_clock<=0)
            {
                float diff=HealthRatio(0)-HealthRatio(1);
                FinishRound(Math.Abs(diff)<0.00001f?null:diff>0?0:1);
            }
            UpdateStage(delta);
        }
        catch(Exception e){_error=e.Message;GD.PushError("[ImportedMatch] "+e);}
        QueueRedraw();
    }
    private void UpdateStage(double delta)
    {
        if(_stageVisual==null)return;
        float desired=(_round.Left.Action.X+_round.Right.Action.X)*.5f;
        float travel=Math.Max(0,_half-160);
        _cameraX=Mathf.Lerp(_cameraX,Math.Clamp(desired,-travel,travel),delta==0?1f:.15f);
        _stageVisual.Position=new(480-(StageRuntime.WorldCenterX+_cameraX)*Unit,Ground-StageRuntime.WorldGroundY*Unit);
        _stageVisual.SetCamera(new(StageRuntime.WorldCenterX+_cameraX,StageRuntime.WorldGroundY-(Ground-270)/Unit),4,4);
        _stageVisual.Advance(delta,false);
    }
    private Vector2 Screen(float x,float y)=>new(480+(x-_cameraX)*Unit,Ground+y*Unit);
    private void Pose(int seat,SourceActionElement a,Vector2 origin,int facing,float scaleX=1,float scaleY=1)
    {
        if(a.Group<0||a.Image<0||!_roles[seat].Sprites.TryGetValue((a.Group,a.Image),out var s))return;
        float fx=facing*(a.Flip.Contains('H',StringComparison.OrdinalIgnoreCase)?-1:1);
        float fy=a.Flip.Contains('V',StringComparison.OrdinalIgnoreCase)?-1:1;
        DrawSetTransform(origin+new Vector2(facing*a.X*Unit*scaleX,a.Y*Unit*scaleY),-a.Appearance.Angle*Mathf.Pi/180,
            new(fx*Unit*a.Appearance.ScaleX*scaleX,fy*Unit*a.Appearance.ScaleY*scaleY));
        DrawTextureRectRegion(_pages[seat][s.Page],new(-s.AxisX,-s.AxisY,s.Width,s.Height),new(s.X,s.Y,s.Width,s.Height));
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
        foreach(var e in _round.Pair.Explods.Instances.Where(e=>e.RootVisual is {OnTop:false,SpritePriority:<0}))Effect(e);
        Fighter(0,_round.Left.Action);Fighter(1,_round.Right.Action);
        foreach(var h in _round.Pair.Helpers?.Instances??[])Fighter(h.Birth.Seat,h.Cursor,false);
        foreach(var p in _round.Projectiles?.Instances??[])
        {
            var bank=_roles[p.DefinitionSeat].Program.Actions;
            Pose(p.DefinitionSeat,bank.ReadAir(p.Animation,p.Clock).Pose.Frame,Screen(p.X,p.Y),p.Facing,bank.Profile.ScaleX,bank.Profile.ScaleY);
        }
        foreach(var e in _round.Pair.Explods.Instances.Where(e=>e.RootVisual is {} v&&(v.OnTop||v.SpritePriority>=0)))Effect(e);
        for(int i=0;i<2;i++)
        {
            float x=i==0?30:570;
            DrawRect(new(x-3,33,366,24),new Color("#171c25"));
            float hp=HealthRatio(i);
            DrawRect(new(i==0?x:x+360*(1-hp),36,360*hp,18),new Color("#57da88"));
            DrawString(_font,new(x,27),FighterName(i),fontSize:19,modulate:Colors.White);
            DrawString(_font,new(x,77),new string('●',_wins[i]),fontSize:18,modulate:Colors.Gold);
            var actor=i==0?_round.Left.Action:_round.Right.Action;
            float meter=Math.Clamp(actor.Power/3000f,0,1);
            DrawRect(new(x,502,360,16),new Color("#171c25"));
            DrawRect(new(x,502,360*meter,16),new Color("#e4b34d"));
            DrawString(_font,new(x,497),$"POWER {actor.Power}",fontSize:14);
            if(_round.Meters?.At(i) is {} m)
            {
                DrawRect(new(x,60,360,4),Colors.DarkSlateGray);
                DrawRect(new(x,60,360*Math.Clamp(m.Guard/(float)Math.Max(1,m.GuardMax),0,1),4),Colors.DodgerBlue);
                DrawRect(new(x,65,360*Math.Clamp(m.Dizzy/(float)Math.Max(1,m.DizzyMax),0,1),4),Colors.Orange);
            }
        }
        DrawString(_font,new(437,53),Math.Max(0,(_clock+59)/60).ToString("00"),fontSize:35,modulate:Colors.Gold);
        if(_settled&&!_finished)Center(_winner is int w?$"{FighterName(w)} {T("胜利","WINS")}":T("平局","DRAW"),257,32,Colors.Gold);
        if(_paused||_finished||_error!=null)
        {
            DrawRect(new(0,0,960,540),new Color(0,0,0,.65f));
            Center(_error!=null?T("战斗中断","MATCH INTERRUPTED"):_finished?T("对战结束","MATCH OVER"):T("暂停","PAUSE"),181,38,Colors.Gold);
            if(_error!=null)Center(_error.Length>90?_error[..90]:_error,216,12,Colors.OrangeRed);
            string[] items=[_finished||_error!=null?T("再战","REMATCH"):T("继续","RESUME"),T("重新开始","RESTART"),T("返回主菜单","MAIN MENU")];
            for(int i=0;i<items.Length;i++)Center(items[i],268+i*42,24,i==_pauseIndex?Colors.Gold:Colors.White);
        }
    }
    private void Center(string s,float y,int size,Color color)
        =>DrawString(_font,new((960-_font.GetStringSize(s,fontSize:size).X)*.5f,y),s,fontSize:size,modulate:color);
}

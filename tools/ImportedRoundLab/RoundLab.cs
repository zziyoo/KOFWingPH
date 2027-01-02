using Godot;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;

public partial class RoundLab : Node2D
{
    private sealed record SpriteRecord(int Page,int X,int Y,int W,int H,int AxisX,int AxisY);
    private sealed class Art
    {
        public readonly Dictionary<(int,int),SpriteRecord> Sprites=new();
        public readonly Dictionary<int,Texture2D> Pages=new();
        public Art(ImportedRosterCatalog.Loaded role)
        {
            foreach(var (key,s) in role.Sprites)
                Sprites.Add(key,new(s.Page,s.X,s.Y,s.Width,s.Height,s.AxisX,s.AxisY));
            foreach(var (page,bytes) in role.Atlases)
            {
                var img=new Image();
                if(img.LoadPngFromBuffer(bytes.ToArray())!=Error.Ok||img.IsEmpty())
                    throw new InvalidDataException("Invalid verified source atlas.");
                Pages.Add(page,ImageTexture.CreateFromImage(img));
            }
        }
        public Art(string dir,string expectedZip)
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"manifest.json")));
            if(doc.RootElement.GetProperty("sources").GetProperty("zip_sha256").GetString()!=expectedZip)
                throw new InvalidDataException("Visual archive differs from live source bank.");
            foreach(var s in doc.RootElement.GetProperty("sprites").EnumerateArray())
            {
                int I(string n)=>s.GetProperty(n).GetInt32();
                var r=s.GetProperty("region"); int R(string n)=>r.GetProperty(n).GetInt32();
                Sprites.TryAdd((I("group"),I("image")),new(R("page"),R("x"),R("y"),R("w"),R("h"),I("origin_x"),I("origin_y")));
            }
            foreach(int page in Sprites.Values.Select(s=>s.Page).Distinct())
            {
                var im=Image.LoadFromFile(Path.Combine(dir,$"atlas-{page:000}.png"));
                if(im==null||im.IsEmpty())throw new InvalidDataException("Missing source atlas page.");
                Pages.Add(page,ImageTexture.CreateFromImage(im));
            }
        }
    }

    private readonly HashSet<Key> _held=[];
    private readonly HashSet<(int,int,int)> _missingSprites=[];
    private readonly SourceUnifiedRootProgram[] _banks=new SourceUnifiedRootProgram[2];
    private readonly Art[] _art=new Art[2];
    private SourceImportedRoundProgram? _program;
    private SourceImportedRoundCursor? _round;
    private string _status="Loading";
    private bool _embedded;
    private Action? _embeddedExit;
    private readonly Dictionary<string,string> _embeddedNames=new();
    private bool _captureSmoke,_captureGuardSmoke,_captureHeavy,_captureGuardSeen;
    private bool _selectSmoke,_pairedSmoke,_gpSmoke,_forceGp,_pairedLock,_throwSmoke,_throwStrikeSmoke,_throwSeen;
    private int _pairedActiveTicks;
    private string _dataRoot="";
    private string[] _roles=["3","0"];
    private string[] _availableRoles=[];
    private ImportedRosterCatalog? _standaloneCatalog;
    private bool _ioriSmoke;
    private readonly Dictionary<string,(SourceUnifiedRootProgram Bank,Art Visuals)> _loaded=new();
    private readonly HashSet<string> _selectedDuringSmoke=[];
    private bool _koSmoke,_metered,_meterSmoke,_meterGuard,_meterSeen,_reversalSmoke,_antiwaveSmoke;
    private bool _helperWaveSmoke,_helperWaveWhiff,_helperWaveStrong,_helperWaveBorn,_helperWaveArmed;
    private int _helperWaveNativeId;
    private int _meterLocked;
    private int _koPhase=-1;
    private bool _blocked,_debug,_smoke,_startupSmoke,_movementSmoke,_guardSmoke,_lowGuard,_basicSmoke,_jumpSmoke,_forwardJump,_jumpAttack,_jumpHit,_jumpAttackSent,_jumpAttackReleased,_airReceiver;
    private bool _leftAir,_rightAir,_leftLanded,_rightLanded,_jumpReleased,_crossSmoke,_crossed,_rightTurned,_leftTurned,_crossInput,_crossInputReleased,_crossMirror,_crossCrouch,_airPushSmoke,_airPushSeen,_crossHit,_crossHitSent,_crossHitReleased,_specialSmoke,_specialGuard,_projectileSmoke,_projectileGuard,_projectileClash,_projectileHeavy,_projectileBorn,_projectileCancelled;
    private float _leftApex,_rightApex,_airTrigger=-55;
    private int _attackAt=-1;
    private Key _basicKey=Key.J;
    private bool _rightMoved,_leftCrouched,_rightCrouched,_guarded;
    private float _startRightX;
    private int _smokeTick,_smokePaid,_draws,_rollbackSteps;
    private bool _anonymousSmoke,_anonymousSeen,_fallSmoke,_groundImpactSeen,_ukemiSmoke,_ukemiGround,_ukemiSent,_ukemiReleased,_groundLaunch,_denyUkemi,_pushSmoke,_pushDisabledSeen,_airBackSmoke,_airBackPressed,_airGroundGuard,_borrowedSmoke,_borrowedSeen,_borrowedReturned;
    private int _fallDownFrames,_fallDownExpected=-1;
    private readonly Dictionary<int,(float X,float Y)> _anonymousPositions=[];
    private readonly HashSet<int> _receiverStates=[];
    private bool _smokeMoved,_smokeAttack,_smokeRecovered;
    private float _startX;
    private readonly string[] _names=["P1","P2"];
    private float _x0=-65,_x1=65;
    private static SourceUnifiedRootProgram LoadBank(string dir,bool gp=false,bool force=false,bool lockGuard=false,bool lockDizzy=false)
    {
        byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));
        var m=F("source-unified-root.json");var act=F("source-action-bank.json");
        if(gp||lockGuard||lockDizzy)
        {
            // Explicit diagnostic author overlay, never silently applied to live fighters.
            var doc=JsonNode.Parse(act)!;var manifest=JsonNode.Parse(m)!;
            if(lockGuard)doc["profile"]!["dataGuardPoints"]=20;
            if(lockDizzy)doc["profile"]!["dataDizzyPoints"]=20;
            if(gp)foreach(var row in doc["animations"]!.AsArray())
                foreach(var f in row!["elements"]!.AsArray())
                    if(row["id"]!.GetValue<int>() is 200 or 205)
                    {
                        f!["guardPoint"]=JsonNode.Parse("[[-120,-110,120,0]]");
                        f["guardPointRule"]=JsonNode.Parse(force?"{\"mode\":\"forceGuard\",\"postures\":\"SCA\",\"classes\":\"NA,SA,HA,SP\"}":
                            "{\"mode\":\"retainGuard\",\"chip\":\"none\",\"receiverPause\":\"guardPause\",\"postures\":\"SCA\",\"classes\":\"NA,SA,HA,SP\"}");
                        foreach(var b in f["attack"]!.AsArray()){b![0]=-260;b[2]=-200;}
                    }
            act=JsonSerializer.SerializeToUtf8Bytes(doc);manifest["products"]!["source-action-bank.json"]=Convert.ToHexString(SHA256.HashData(act)).ToLowerInvariant();
            m=JsonSerializer.SerializeToUtf8Bytes(manifest);
        }
        return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),
            F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
    }
    internal void ConfigureImported(ImportedRosterCatalog.Loaded left,ImportedRosterCatalog.Loaded right,bool chinese,Action exit)
    {
        if(IsInsideTree())throw new InvalidOperationException("Configure before opening a round.");
        _embedded=true;_embeddedExit=exit;
        foreach(var role in new[]{left,right})
        {
            _loaded.TryAdd(role.Entry.Id,(role.Program,new Art(role)));
            _embeddedNames[role.Entry.Id]=chinese?role.Entry.DisplayNameZh:role.Entry.DisplayName;
        }
        _roles=[left.Entry.Id,right.Entry.Id];_availableRoles=_roles.Distinct().ToArray();
        _metered=true;
    }
    public override void _Ready()
    {
        try
        {
            if(_embedded){LoadPair(_roles);GD.Print("[ImportedRound] ready "+string.Join(" / ",_roles));return;}
            var args=OS.GetCmdlineUserArgs();
            string Arg(string key,string fallback){int i=Array.IndexOf(args,key);return i>=0&&i+1<args.Length?args[i+1]:fallback;}
            _dataRoot=Arg("--data",Path.Combine(ProjectSettings.GlobalizePath("res://"),"private-data"));
            _roles=[Arg("--left","3"),Arg("--right","0")];
            if(File.Exists(Path.Combine(_dataRoot,"imported-roster.json")))
            {
                _standaloneCatalog=ImportedRosterCatalog.Open(_dataRoot);
                _availableRoles=_standaloneCatalog.Entries.Select(entry=>entry.Id).ToArray();
                foreach(var entry in _standaloneCatalog.Entries)_embeddedNames[entry.Id]=entry.DisplayName;
            }
            else _availableRoles=Enumerable.Range(0,5).Select(i=>i.ToString()).Where(i=>File.Exists(Path.Combine(_dataRoot,"banks",i,"source-unified-root.json"))&&File.Exists(Path.Combine(_dataRoot,"art",i,"manifest.json"))).ToArray();
            _ioriSmoke=args.Contains("--iori-smoke");
            var roles=_roles;
            _helperWaveSmoke=args.Contains("--helper-wave-smoke");_helperWaveWhiff=args.Contains("--helper-wave-whiff");_helperWaveStrong=args.Contains("--helper-wave-strong");
            _startupSmoke=args.Contains("--startup-smoke");_selectSmoke=args.Contains("--select-smoke");
            _captureSmoke=args.Contains("--capture-smoke");_captureGuardSmoke=args.Contains("--capture-guard");_captureHeavy=args.Contains("--capture-heavy");
            if(_captureSmoke){roles[0]="0";roles[1]="1";}
            _throwStrikeSmoke=args.Contains("--throw-strike-smoke");_throwSmoke=_throwStrikeSmoke||args.Contains("--throw-smoke");_gpSmoke=args.Contains("--gp-smoke");_forceGp=args.Contains("--gp-force");_pairedSmoke=_throwSmoke||_gpSmoke||args.Contains("--trade-smoke");_pairedLock=args.Contains("--paired-lock");
            if(_pairedSmoke){roles[0]=_throwStrikeSmoke?"1":"0";roles[1]=_throwStrikeSmoke?"0":_throwSmoke?"3":"1";}
            _movementSmoke=args.Contains("--movement-smoke");
            _guardSmoke=args.Contains("--guard-smoke");_lowGuard=args.Contains("--low");
            _basicSmoke=args.Contains("--basic-smoke");_koSmoke=args.Contains("--ko-smoke");_meterSmoke=args.Contains("--meter-smoke")||args.Contains("--meter-guard-smoke");_meterGuard=args.Contains("--meter-guard-smoke");_reversalSmoke=args.Contains("--reversal-smoke");_antiwaveSmoke=args.Contains("--antiwave-smoke");_projectileSmoke=_koSmoke||_meterSmoke||_reversalSmoke||_antiwaveSmoke||args.Contains("--projectile-smoke");_projectileGuard=args.Contains("--projectile-guard");_projectileClash=args.Contains("--projectile-clash");_projectileHeavy=args.Contains("--projectile-heavy");_specialSmoke=args.Contains("--special-smoke");_specialGuard=args.Contains("--special-guard");
            _crossHit=args.Contains("--cross-hit");_crossSmoke=_crossHit||args.Contains("--cross-smoke");_crossMirror=args.Contains("--mirror");_crossCrouch=args.Contains("--cross-crouch");_airPushSmoke=args.Contains("--air-push-smoke");_jumpAttack=args.Contains("--jump-attack");_jumpHit=args.Contains("--jump-hit");
            _airTrigger=float.Parse(Arg("--air-trigger","-55"),System.Globalization.CultureInfo.InvariantCulture);_attackAt=int.Parse(Arg("--attack-frame","-1"));
            _borrowedSmoke=args.Contains("--borrowed-smoke");_airGroundGuard=args.Contains("--air-ground-guard");_airBackSmoke=args.Contains("--air-back-smoke");_pushSmoke=args.Contains("--push-smoke");_groundLaunch=args.Contains("--ground-launch");_denyUkemi=args.Contains("--deny-ukemi");_ukemiSmoke=args.Contains("--ukemi-air")||args.Contains("--ukemi-ground")||_denyUkemi;_ukemiGround=args.Contains("--ukemi-ground");_fallSmoke=args.Contains("--fall-smoke")||_ukemiSmoke;_anonymousSmoke=args.Contains("--anonymous-smoke");_airReceiver=args.Contains("--air-receiver");_jumpSmoke=_airPushSmoke||_crossSmoke||args.Contains("--jump-smoke")||_jumpAttack||_jumpHit||_airReceiver;_forwardJump=_crossSmoke||args.Contains("--forward");
            _basicKey=Arg("--button","a") switch{"x"=>Key.U,"y"=>Key.I,"b"=>Key.K,"c"=>Key.L,"z"=>Key.O,_=>Key.J};
            _smoke=_ioriSmoke||_captureSmoke||_selectSmoke||_pairedSmoke||_helperWaveSmoke||_projectileSmoke||_specialSmoke||args.Contains("--smoke")||_startupSmoke||_movementSmoke||_guardSmoke||_basicSmoke||_jumpSmoke;
            _metered=_ioriSmoke||_captureSmoke||_meterSmoke||_pairedSmoke&&!args.Contains("--no-meters")||!_smoke&&!args.Contains("--no-meters");
            if(_ioriSmoke){if(roles[0]!="5"||roles[1]!="1")throw new ArgumentException("Iori smoke requires Iori/Kyo.");_x0=-34;_x1=34;}else if(_captureSmoke){_x0=-34;_x1=34;}else if(_pairedSmoke){_x0=_throwStrikeSmoke?-24:_throwSmoke?-18:-30;_x1=-_x0;}else if(_helperWaveSmoke){if(roles[0]!="4"||roles[1]!="0")throw new ArgumentException("Helper smoke requires Terry/Krizalid.");float hspace=_helperWaveWhiff?100:_helperWaveStrong?50:35;_x0=-hspace;_x1=hspace;}else if(_reversalSmoke){_x0=-30;_x1=30;}else if(_projectileSmoke){float spacing=float.Parse(Arg("--spacing","90"),System.Globalization.CultureInfo.InvariantCulture);if(spacing is <50 or >130)throw new ArgumentException("Invalid projectile spacing.");_x0=-spacing;_x1=spacing;}else if(_specialSmoke||_airPushSmoke||_crossSmoke||_jumpHit||_airReceiver){float spacing=float.Parse(Arg("--spacing","34"),System.Globalization.CultureInfo.InvariantCulture);if(spacing is <20 or >100||!float.IsFinite(spacing))throw new ArgumentException("Invalid jump test spacing.");_x0=-spacing;_x1=spacing;
                _basicKey=Arg("--button","x") switch{"a"=>Key.J,"b"=>Key.K,"y"=>Key.I,"c"=>Key.L,"z"=>Key.O,_=>Key.U};}else if(_jumpSmoke){_x0=-115;_x1=115;}else if(_guardSmoke||_basicSmoke){_x0=-35;_x1=35;}else if(_smoke&&!_startupSmoke&&!_movementSmoke){_x0=55;_x1=120;}
            LoadPair(roles);
            GD.Print($"LAB READY {_names[0]} vs {_names[1]}, atlas pages {_art[0].Pages.Count}+{_art[1].Pages.Count}");
        }
        catch(Exception e){_status=e.Message;_blocked=true;GD.PushError(e.ToString());if(_smoke)GetTree().Quit(2);}
    }
    private (SourceUnifiedRootProgram Bank,Art Visuals) LoadRole(string id,int seat)
    {
        if(!_availableRoles.Contains(id))throw new InvalidDataException($"Role {id} missing source bank or art.");
        bool gp=_gpSmoke&&seat==1;
        bool guard=_gpSmoke&&_pairedLock&&seat==1;
        bool dizzy=_pairedSmoke&&!_gpSmoke&&_pairedLock;
        if(!gp&&!guard&&!dizzy&&_loaded.TryGetValue(id,out var cached))return cached;
        if(_standaloneCatalog!=null&&!gp&&!guard&&!dizzy)
        {
            var verified=_standaloneCatalog.Load(id);
            var loaded=(verified.Program,new Art(verified));_loaded[id]=loaded;return loaded;
        }
        var bank=LoadBank(Path.Combine(_dataRoot,"banks",id),gp,_forceGp,guard,dizzy);
        var result=(bank,new Art(Path.Combine(_dataRoot,"art",id),bank.Actions.Archive));
        if(!gp&&!guard&&!dizzy)_loaded[id]=result;
        return result;
    }
    private void LoadPair(string[] roles)
    {
        var left=LoadRole(roles[0],0);var right=LoadRole(roles[1],1);
        var program=new SourceImportedRoundProgram(left.Bank,right.Bank,new(-160,160));
        _banks[0]=left.Bank;_banks[1]=right.Bank;_art[0]=left.Visuals;_art[1]=right.Visuals;
        for(int i=0;i<2;i++)_names[i]=_embeddedNames.GetValueOrDefault(roles[i])??_banks[i].Labels?.Name??$"P{i+1}";
        _roles=roles.ToArray();_program=program;_missingSprites.Clear();
        ResetRound();
    }
    private void CycleRole(int seat)
    {
        if(_availableRoles.Length<2)return;
        var next=_roles.ToArray();next[seat]=_availableRoles[(Array.IndexOf(_availableRoles,next[seat])+1)%_availableRoles.Length];
        try{LoadPair(next);GD.Print($"LAB SELECTED {_names[0]} vs {_names[1]}");}
        catch(Exception e){_blocked=true;_status=$"Role selection failed: {e.Message}";GD.PushError(e.ToString());QueueRedraw();}
    }
    internal (int Frame,float X,bool Blocked) EmbeddedProbe()=> (_round?.Left.Action.Frame??-1,_round?.Left.Action.X??0,_blocked);
    private void ResetRound()
    {
        if(_program==null)return;
        _round=_program.Begin(_x0,_x1,1);_blocked=false;_held.Clear();
        _status="LIVE SOURCE ROUND";QueueRedraw();_startX=_round.Left.Action.X;_startRightX=_round.Right.Action.X;
    }
    public override void _Input(InputEvent ev)
    {
        if(ev is not InputEventKey k)return;
        var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
        if(k.Pressed)
        {
            if(_embedded&&!k.Echo&&key==Key.Escape)
            {
                if(_embeddedExit!=null)Callable.From(_embeddedExit).CallDeferred();
                GetViewport().SetInputAsHandled();return;
            }
            _held.Add(key);
            if(!k.Echo&&key==Key.R&&!_smoke)ResetRound();
            if(!k.Echo&&(key==Key.F1||key==Key.Ctrl)){_debug=!_debug;QueueRedraw();}
            if(!_embedded&&!k.Echo&&(!_smoke||_selectSmoke))
            {
                if(key==Key.F2)CycleRole(0);
                if(key==Key.F3)CycleRole(1);
                if(key==Key.F4){_metered=!_metered;ResetRound();}
            }
        }
        else _held.Remove(key);
    }
    public override void _Notification(int what){if(what==NotificationApplicationFocusOut)_held.Clear();}
    private SourceCommandKeys Keys(int seat)
    {
        Key[] map=seat==0?[Key.W,Key.S,Key.A,Key.D,Key.J,Key.K,Key.L,Key.U,Key.I,Key.O]:
            [Key.Up,Key.Down,Key.Left,Key.Right,Key.Kp1,Key.Kp2,Key.Kp3,Key.Kp4,Key.Kp5,Key.Kp6];
        SourceCommandKeys[] flags=[SourceCommandKeys.Up,SourceCommandKeys.Down,SourceCommandKeys.Left,SourceCommandKeys.Right,
            SourceCommandKeys.A,SourceCommandKeys.B,SourceCommandKeys.C,SourceCommandKeys.X,SourceCommandKeys.Y,SourceCommandKeys.Z];
        SourceCommandKeys value=0;
        for(int i=0;i<map.Length;i++)if(_held.Contains(map[i]))value|=flags[i];
        return value;
    }
    private void Press(Key key,bool down)=>Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=key,Keycode=key,Pressed=down});
    private void SmokeInput()
    {
        // Same Godot keyboard event path as a real player; no direct source input injection.
        if(_ioriSmoke)
        {
            if(_smokeTick==12)Press(Key.D,true);
            if(_smokeTick==13){Press(Key.D,false);Press(Key.S,true);}
            if(_smokeTick==14){Press(Key.S,false);Press(Key.A,true);}
            if(_smokeTick==15){Press(Key.A,false);Press(Key.J,true);}
            if(_smokeTick==16)Press(Key.J,false);
            return;
        }
        if(_captureSmoke)
        {
            Key punch=_captureHeavy?Key.K:Key.J;
            if(_smokeTick==12)Press(Key.S,true);
            if(_smokeTick==13)Press(Key.D,true);
            if(_smokeTick==14)Press(Key.S,false);
            if(_smokeTick==15){Press(Key.D,false);Press(punch,true);}
            if(_smokeTick==16){Press(punch,false);if(_captureGuardSmoke)Press(Key.Right,true);}
            if(_smokeTick==29&&_captureGuardSmoke)Press(Key.Right,false);
            return;
        }
        if(_helperWaveSmoke)
        {
            Key punch=_helperWaveStrong?Key.I:Key.U;
            if(_smokeTick==15)Press(Key.S,true);
            if(_smokeTick==16)Press(Key.D,true);
            if(_smokeTick==17)Press(Key.S,false);
            if(_smokeTick==18)Press(punch,true);
            if(_smokeTick==19){Press(punch,false);Press(Key.D,false);}
            return;
        }
        if(_reversalSmoke||_antiwaveSmoke)
        {
            if(_smokeTick==0){Press(Key.S,true);if(_reversalSmoke)Press(Key.Kp4,true);}
            if(_smokeTick==1){Press(Key.D,true);if(_reversalSmoke)Press(Key.Kp4,false);}
            if(_smokeTick==2)Press(Key.S,false);
            if(_smokeTick==3){Press(Key.D,false);Press(Key.U,true);}
            if(_smokeTick==4)Press(Key.U,false);
            if(_antiwaveSmoke)
            {
                if(_smokeTick==14)Press(Key.Down,true);
                if(_smokeTick==15)Press(Key.Left,true);
                if(_smokeTick==16)Press(Key.Down,false);
                if(_smokeTick==17){Press(Key.Left,false);Press(Key.Kp4,true);}
                if(_smokeTick==18)Press(Key.Kp4,false);
            }
            return;
        }
        if(_meterSmoke)
        {
            var meter=_round?.Meters?.Right;
            bool active=meter?.Active==true;
            if(_meterGuard)Press(Key.Right,!_meterSeen&&meter?.InputLocked!=true&&_round?.Projectiles?.Instances.Any(x=>x.Phase==SourceImportedProjectilePhase.Active)==true);
            Press(Key.Up,active&&_smokeTick%2==0);Press(Key.Kp1,active&&_smokeTick%2==0);
            Press(Key.Kp4,_meterSeen&&meter?.InputLocked==false);
            if(_meterSeen||meter?.InputLocked==true)return;
            if(_koPhase<0&&_round is {} cc&&cc.Left.Action.State==0&&cc.Right.Action.State==0&&cc.Projectiles?.Instances.Count is null or 0)_koPhase=0;
            if(_koPhase==0)Press(Key.S,true);
            if(_koPhase==1)Press(Key.D,true);
            if(_koPhase==2)Press(Key.S,false);
            if(_koPhase==3){Press(Key.D,false);Press(Key.U,true);}
            if(_koPhase==4)Press(Key.U,false);
            if(_koPhase>=0)_koPhase=_koPhase==4?-1:_koPhase+1;
            return;
        }
        if(_koSmoke)
        {
            if(_koPhase<0&&_round is {} current&&current.Left.Action.State==0&&current.Right.Action.State==0&&current.Projectiles?.Instances.Count is null or 0)_koPhase=0;
            if(_koPhase==0)Press(Key.S,true);
            if(_koPhase==1)Press(Key.D,true);
            if(_koPhase==2)Press(Key.S,false);
            if(_koPhase==3){Press(Key.D,false);Press(Key.U,true);}
            if(_koPhase==4)Press(Key.U,false);
            if(_koPhase>=0)_koPhase=_koPhase==4?-1:_koPhase+1;
            return;
        }
        if(_projectileSmoke)
        {
            if(_smokeTick==0){Press(Key.S,true);if(_projectileClash)Press(Key.Down,true);}
            if(_smokeTick==1){Press(Key.D,true);if(_projectileClash)Press(Key.Left,true);}
            if(_smokeTick==2){Press(Key.S,false);if(_projectileClash)Press(Key.Down,false);}
            if(_smokeTick==3){Press(Key.D,false);Press(_projectileHeavy?Key.I:Key.U,true);if(_projectileClash){Press(Key.Left,false);Press(_projectileHeavy?Key.Kp5:Key.Kp4,true);}}
            if(_smokeTick==4){Press(_projectileHeavy?Key.I:Key.U,false);if(_projectileClash)Press(_projectileHeavy?Key.Kp5:Key.Kp4,false);}
            if(_projectileGuard&&_smokeTick==24)Press(Key.Right,true);
            if(_projectileGuard&&_smokePaid>0)Press(Key.Right,false);
            return;
        }
        if(_specialSmoke)
        {
            if(_smokeTick==0)Press(Key.S,true);
            if(_smokeTick==1)Press(Key.A,true);
            if(_smokeTick==2)Press(Key.S,false);
            if(_smokeTick==3){Press(Key.A,false);Press(Key.J,true);}
            if(_smokeTick==4){Press(Key.J,false);if(_specialGuard)Press(Key.Right,true);}
            if(_specialGuard&&_smokePaid>=3)Press(Key.Right,false);
            return;
        }
        if(_jumpSmoke)
        {
            if(_airReceiver)
            {
                if(_smokeTick==0&&!_groundLaunch)Press(Key.Up,true);
                if(_rightAir&&!_jumpReleased){Press(Key.Up,false);_jumpReleased=true;}
                if(_airBackSmoke&&_rightAir&&!_airBackPressed){Press(Key.Right,true);_airBackPressed=true;}
                if(_airBackPressed&&_round?.Ground!=null)Press(Key.Right,false);
                if((_rightAir||_groundLaunch)&&!_jumpAttackSent&&_round is {} ar&&(_attackAt>=0?_smokeTick>=_attackAt:ar.Right.Action.VelocityY>0&&ar.Right.Action.Y>=_airTrigger)){Press(_fallSmoke?Key.K:_basicKey,true);if(_fallSmoke)Press(Key.I,true);_jumpAttackSent=true;}
                else if(_jumpAttackSent&&!_jumpAttackReleased){Press(_fallSmoke?Key.K:_basicKey,false);if(_fallSmoke)Press(Key.I,false);_jumpAttackReleased=true;}
                if(_ukemiSmoke&&_round is {} recover&&recover.Right.Action.State==5050&&!_ukemiSent)
                {
                    var target=recover.Right.Action;
                    bool ready=_ukemiGround?target.VelocityY>0&&target.Y>=-20:target.VelocityY>=-1&&target.Y< -25;
                    if(ready){Press(Key.Kp4,true);Press(Key.Kp1,true);_ukemiSent=true;GD.Print($"LAB UKEMI INPUT y={target.Y:R} vy={target.VelocityY:R}");}
                }
                else if(_ukemiSent&&!_ukemiReleased){Press(Key.Kp4,false);Press(Key.Kp1,false);_ukemiReleased=true;}
                return;
            }
            if(_crossSmoke||_airPushSmoke)
            {
                if(_smokeTick==0)
                {
                    if(_airPushSmoke){Press(Key.W,true);Press(Key.D,true);Press(Key.Up,true);Press(Key.Left,true);}
                    else if(_crossMirror){Press(Key.Up,true);Press(Key.Left,true);if(_crossCrouch)Press(Key.S,true);}
                    else {Press(Key.W,true);Press(Key.D,true);if(_crossCrouch)Press(Key.Down,true);}
                }
                if(!_jumpReleased&&(_airPushSmoke?_leftAir&&_rightAir:_crossMirror?_rightAir:_leftAir))
                {
                    foreach(var k in new[]{Key.W,Key.D,Key.Up,Key.Left})Press(k,false);
                    _jumpReleased=true;
                }
                if(!_airPushSmoke&&_round is {} c&&c.Left.Action.X>c.Right.Action.X&&!_crossInput)
                {
                    Press(_crossMirror?Key.A:Key.Right,true);_crossInput=true;
                }
                else if(_crossInput&&!_crossInputReleased){Press(_crossMirror?Key.A:Key.Right,false);_crossInputReleased=true;}
                if(_crossCrouch&&_crossInputReleased){Press(_crossMirror?Key.S:Key.Down,false);}
                if(_crossHit&&_leftTurned&&!_crossHitSent){Press(_crossMirror?Key.Kp4:Key.U,true);_crossHitSent=true;}
                else if(_crossHitSent&&!_crossHitReleased){Press(_crossMirror?Key.Kp4:Key.U,false);_crossHitReleased=true;}
                return;
            }
            if(_smokeTick==0){Press(Key.W,true);if(_forwardJump)Press(Key.D,true);else if(!_jumpAttack&&!_jumpHit)Press(Key.Up,true);}
            if(!_jumpReleased&&_leftAir&&(_forwardJump||_jumpAttack||_jumpHit||_rightAir))
            {
                Press(Key.W,false);Press(Key.Up,false);Press(Key.D,false);_jumpReleased=true;
            }
            if((_jumpAttack||_jumpHit)&&_leftAir&&!_jumpAttackSent&&_round is {} j&&(!_jumpHit||j.Left.Action.VelocityY>0&&j.Left.Action.Y>=-60)){Press(_jumpHit?_basicKey:Key.U,true);if(_airGroundGuard)Press(Key.Right,true);_jumpAttackSent=true;}
            else if(_jumpAttackSent&&!_jumpAttackReleased){Press(_jumpHit?_basicKey:Key.U,false);_jumpAttackReleased=true;}
            return;
        }
        if(_movementSmoke)
        {
            if(_smokeTick==0){Press(Key.D,true);Press(Key.Left,true);}
            if(_smokeTick==8){Press(Key.D,false);Press(Key.Left,false);Press(Key.S,true);Press(Key.Down,true);}
            if(_smokeTick==20){Press(Key.S,false);Press(Key.Down,false);}
            return;
        }
        if(_guardSmoke||_basicSmoke)
        {
            var k=_guardSmoke?Key.J:_basicKey;
            if(_smokeTick==0)Press(k,true);
            if(_smokeTick==1){Press(k,false);if(_guardSmoke)Press(Key.Right,true);}
            if(_smokeTick==2&&_guardSmoke&&_lowGuard)Press(Key.Down,true);
            return;
        }
        if(_smokeTick==0){Press(Key.D,true);Press(Key.Right,true);}
        if(_smokeTick==28){Press(Key.D,false);Press(Key.Right,false);}
        if(_smokeTick==29)Press(Key.U,true);
        if(_smokeTick==30)Press(Key.U,false);
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_round==null||_program==null||_blocked)return;
        if(_selectSmoke)
        {
            // Exercise real keyboard callbacks, including the mode and both selectors.
            var oldLeft=_banks[0].Actions.Archive;var oldRight=_banks[1].Actions.Archive;var oldMode=_metered;
            Press(Key.F2,true);Press(Key.F2,false);Input.FlushBufferedEvents();
            Press(Key.F3,true);Press(Key.F3,false);Input.FlushBufferedEvents();
            Press(Key.F4,true);Press(Key.F4,false);Input.FlushBufferedEvents();
            bool changed=oldLeft!=_banks[0].Actions.Archive&&oldRight!=_banks[1].Actions.Archive&&oldMode!=_metered&&_round.Left.Action.Frame==1;
            _selectedDuringSmoke.Add(_roles[0]);
            for(int i=1;i<_availableRoles.Length;i++){Press(Key.F2,true);Press(Key.F2,false);Input.FlushBufferedEvents();_selectedDuringSmoke.Add(_roles[0]);}
            changed&=_selectedDuringSmoke.Count==_availableRoles.Length&&_availableRoles.Length>=2&&!_blocked;
            GD.Print($"LAB SELECT {(changed?"PASS":"FAIL")} {_names[0]} vs {_names[1]} meter={_metered} roles={string.Join(",",_selectedDuringSmoke.Order())}");
            GetTree().Quit(changed?0:15);return;
        }
        if(_pairedSmoke)
        {
            if(_throwSmoke)
            {
                if(_smokeTick==1){Press(Key.D,true);Press(Key.I,true);}
                if(_smokeTick==2){Press(Key.I,false);if(_throwStrikeSmoke)Press(Key.D,false);}
                if(_smokeTick==3)Press(Key.D,false);
            }
            else
            {
                if(_smokeTick==1){Press(Key.U,true);Press(Key.Kp4,true);}
                if(_smokeTick==2){Press(Key.U,false);Press(Key.Kp4,false);}
            }
            Input.FlushBufferedEvents();
        }
        else if(_smoke&&!_startupSmoke){SmokeInput();Input.FlushBufferedEvents();}
        var before=_round;var input=new SourceImportedRoundInput(before.Left.Action.Frame,Keys(0),Keys(1));
        if(_smoke&&(_smokeTick>=26&&_smokeTick<=35))GD.Print($"LAB INPUT {_smokeTick} {input.Left}/{input.Right} state={before.Left.Action.State} x={before.Left.Action.X:R}/{before.Right.Action.X:R}");
        SourceImportedRoundStep step;
        try{step=_metered?_program.StepMeteredCombat(before,input):_program.StepAirCombat(before,input);}
        catch(Exception e){_blocked=true;_status=$"SOURCE BOUNDARY: {e.Message}";GD.PushError(e.ToString());QueueRedraw();if(_smoke)GetTree().Quit(3);return;}
        if(_ioriSmoke)
        {
            if(step.Status!=SourceImportedRoundStatus.Advanced){GD.Print($"LAB IORI FAIL {input.Frame}: {step.Reason}");GetTree().Quit(16);return;}
            var replay=_program.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input);
            if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After))||
                JsonSerializer.Serialize(replay.ReactionVisuals)!=JsonSerializer.Serialize(step.ReactionVisuals))
            {GD.Print("LAB IORI REPLAY FAIL");GetTree().Quit(16);return;}
            _round=step.After;_smokeTick++;_rollbackSteps++;
            var ledger=_round.Continuity!;var a=_round.Left.Action;var d=_round.Right.Action;
            _throwSeen|=_round.ThrowCapture!=null;_receiverStates.Add(d.State);
            bool settled=_throwSeen&&_round.ThrowCapture==null&&ledger.CompletedThrowTimeline is {Released:true};
            if(settled&&a.State==0&&d.State==0&&a.Control&&d.Control||_smokeTick>=360)
            {
                bool pass=settled&&a.State==0&&d.State==0&&a.Control&&d.Control&&_rollbackSteps==_smokeTick&&
                    ledger.Paid.Count==2&&ledger.ThrowPayments is {Count:1}&&ledger.ThrowPayments[0].Damage==50&&ledger.Life(1)==896&&
                    new[]{1307,1308,5101,5110,5120}.All(_receiverStates.Contains);
                GD.Print($"LAB IORI {(pass?"PASS":"FAIL")} ticks={_smokeTick} hp={ledger.Life(1)} rollback={_rollbackSteps}");
                GetTree().Quit(pass?0:16);
            }
            QueueRedraw();return;
        }
        if(_captureSmoke)
        {
            if(step.Status!=SourceImportedRoundStatus.Advanced){GD.Print($"LAB CAPTURE FAIL {input.Frame}: {step.Reason}");GetTree().Quit(15);return;}
            var replay=_program.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input);
            if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After))||
                JsonSerializer.Serialize(replay.ReactionVisuals)!=JsonSerializer.Serialize(step.ReactionVisuals))
                {GD.Print("LAB CAPTURE REPLAY FAIL");GetTree().Quit(15);return;}
            _round=step.After;_smokeTick++;_rollbackSteps++;
            var ledger=_round.Continuity!;var a=_round.Left.Action;var d=_round.Right.Action;
            _throwSeen|=_round.ThrowCapture!=null;
            _captureGuardSeen|=step.Decisions?.Any(x=>x.Receipt is {Guarded:true,ReceiverState:150,Damage:10,AttackerFreeze:11,ReceiverShake:12})==true;
            bool settled=_captureGuardSmoke?_captureGuardSeen&&ledger.Paid.Count==1:
                _throwSeen&&_round.ThrowCapture==null&&ledger.CompletedThrowTimeline is {Released:true};
            if(_captureGuardSmoke&&(_throwSeen||(ledger.ThrowPayments?.Count??0)!=0))
                {GD.Print("LAB CAPTURE INVALID GUARD TRANSFER");GetTree().Quit(15);return;}
            if(settled&&a.State==0&&d.State==0&&a.Control&&d.Control||_smokeTick>=360)
            {
                bool pass=settled&&a.State==0&&d.State==0&&a.Control&&d.Control&&_rollbackSteps==_smokeTick&&
                    (_captureGuardSmoke?ledger.Paid.Count==1&&ledger.Paid[0].Receipt.Guarded&&ledger.Life(1)==990:
                        ledger.Paid.Count==0&&ledger.ThrowPayments is {Count:1}&&ledger.ThrowPayments[0].Damage==95&&ledger.Life(1)==905);
                GD.Print($"LAB CAPTURE {(pass?"PASS":"FAIL")} guard={_captureGuardSmoke} heavy={_captureHeavy} ticks={_smokeTick} hp={ledger.Life(1)} rollback={_rollbackSteps}");
                GetTree().Quit(pass?0:15);
            }
            QueueRedraw();return;
        }
        if(_pairedSmoke)
        {
            if(step.Status!=SourceImportedRoundStatus.Advanced){GD.Print($"LAB PAIRED FAIL {input.Frame}: {step.Reason}");GetTree().Quit(15);return;}
            var replay=_metered?_program.StepMeteredCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input):
                _program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input);
            if(replay.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replay.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
                {GD.Print("LAB PAIRED REPLAY FAIL");GetTree().Quit(15);return;}
            _round=step.After;_smokeTick++;_rollbackSteps++;
            var ledger=_round.Continuity!;int count=ledger.Paid.Count;
            _throwSeen|=_round.ThrowCapture!=null;
            bool settled=_throwStrikeSmoke?_throwSeen&&_round.ThrowCapture==null&&ledger.CompletedThrowTimeline?.Strike?.Receipt.Damage==100&&count==1&&ledger.Paid[0].Receipt.Damage==100:_throwSmoke?_throwSeen&&_round.ThrowCapture==null&&ledger.ThrowPayments is {Count:1}&&ledger.ThrowPayments[0].Damage==95&&count==0:_gpSmoke?count==1&&ledger.Paid[0].Receipt.GuardPoint&&ledger.Paid[0].Receipt.RetainedGuardPoint!=_forceGp:
                count==2&&ledger.TradeProof!=null;
            if(_metered&&_round.Meters is {} meters)
            {
                if(_gpSmoke?meters.Right.Phase==SourceImportedMeterPhase.GuardBreak:_throwStrikeSmoke?meters.Right.Phase==SourceImportedMeterPhase.Dizzy:meters.Left.Phase==SourceImportedMeterPhase.Dizzy&&meters.Right.Phase==SourceImportedMeterPhase.Dizzy)_pairedActiveTicks++;
            }
            if(settled&&_round.Left.Action.State==0&&_round.Right.Action.State==0&&_round.Left.Action.Control&&_round.Right.Action.Control||
               _smokeTick>=(_throwStrikeSmoke?380:260))
            {
                bool pass=settled&&_round.Left.Action.Control&&_round.Right.Action.Control&&(!_pairedLock||_pairedActiveTicks==(_gpSmoke?80:_throwSmoke&&!_throwStrikeSmoke?0:180))&&
                    (!_metered||ledger.Paid.All(x=>x.Receipt.MeterDamage!=null));
                GD.Print($"LAB PAIRED {(pass?"PASS":"FAIL")} throw={_throwSmoke} throwStrike={_throwStrikeSmoke} metered={_metered} gp={_gpSmoke} force={_forceGp} paid={count} throwPaid={ledger.ThrowPayments?.Count??0} ticks={_smokeTick} locks={_pairedActiveTicks} rollback={_rollbackSteps}");
                GetTree().Quit(pass?0:15);
            }
            QueueRedraw();return;
        }
        if(step.Status!=SourceImportedRoundStatus.Advanced)
        {
            _blocked=true;_status=$"{step.Status}: {step.Reason}";GD.Print($"LAB REFUSAL frame={input.Frame} {_status}");
            if(_helperWaveSmoke)
            {
                var hit=step.Contacts.FirstOrDefault(c=>c.Helper!=null);
                var replay=_program.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before)),input);
                bool pass=!_helperWaveWhiff&&_helperWaveBorn&&hit?.Helper?.NativeId==_helperWaveNativeId&&hit.Activation.Kind=="hitdef"&&
                    step.Status==SourceImportedRoundStatus.ContactPending&&step.Reason=="Unlinked independent helper-hit settlement."&&
                    before.Continuity?.Paid.Count==0&&_rollbackSteps==_smokeTick&&
                    replay.Status==step.Status&&System.Text.Json.JsonSerializer.Serialize(replay.Contacts)==System.Text.Json.JsonSerializer.Serialize(step.Contacts)&&
                    SourceImportedRoundCheckpoint.Capture(before).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After));
                GD.Print($"LAB HELPER CONTACT BOUNDARY {(pass?"PASS":"FAIL")} tick={_smokeTick} native={_helperWaveNativeId} line={hit?.Activation.Line} paid={before.Continuity?.Paid.Count}");
                GetTree().Quit(pass?0:3);return;
            }
            if(_smoke)GetTree().Quit(3);
        }
        else
        {
            if(_helperWaveSmoke||_projectileSmoke||_specialSmoke||_crossSmoke||_airPushSmoke||_airReceiver)
            {
                var restored=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(before));
                var replayStep=_metered?_program.StepMeteredCombat(restored,input):_program.StepAirCombat(restored,input);
                if(replayStep.Status!=step.Status||!SourceImportedRoundCheckpoint.Capture(replayStep.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(step.After)))
                {GD.Print("LAB AIR REPLAY DIVERGED");GetTree().Quit(5);return;}
                _rollbackSteps++;
                foreach(var effect in step.After.Pair.Explods.Instances.Where(e=>e.SourceId==-1))
                {
                    var position=((float)effect.X.ToDouble(),(float)effect.Y.ToDouble());
                    if(effect.BindTime!=0||_anonymousPositions.TryGetValue(effect.InstanceId,out var prior)&&position!=prior)
                    {GD.Print("LAB ANONYMOUS BIND DIVERGED");GetTree().Quit(6);return;}
                    if(_anonymousPositions.TryAdd(effect.InstanceId,position))
                        GD.Print($"LAB ANONYMOUS BIRTH state={effect.SourceState} animation={effect.Animation} id={effect.SourceId} bind={effect.BindTime}");
                    _anonymousSeen|=effect.Animation==6052&&effect.SourceState==53;
                }
                _receiverStates.Add(step.After.Right.Action.State);
                if(step.After.Right.Action.BorrowedStateOwner is string borrowed)
                {
                    if(borrowed!=_banks[0].Actions.Identity||step.After.Right.Action.Identity!=_banks[1].Actions.Identity||step.After.Right.Action.State is not (290 or 291 or 292 or 293))
                    {GD.Print("LAB BORROWED OWNERSHIP DIVERGED");GetTree().Quit(7);return;}
                    if(!_borrowedSeen)GD.Print($"LAB BORROWED STATE owner=left animationOwner=right state={step.After.Right.Action.State}");
                    _borrowedSeen=true;
                }
                else if(_borrowedSeen)_borrowedReturned=true;
                if(step.After.Right.Action.PushDisabled&&!_pushDisabledSeen){_pushDisabledSeen=true;GD.Print($"LAB PLAYERPUSH DISABLED state={step.After.Right.Action.State}");}
                if(_fallSmoke)
                {
                    if(step.After.Ground?.Receipt.FallFacts is {} fall)_fallDownExpected=fall.DownTime;
                    if(step.After.Right.Action.State==5110)_fallDownFrames++;
                    _groundImpactSeen|=step.ReactionVisuals?.Any(e=>e.Seat==1&&e.Effect.Kind=="groundimpactfx")==true;
                }
                if(step.After.Ground is {Paid:false} hit)
                    GD.Print($"LAB AIR RECEIPT state={hit.Receipt.ReceiverState} damage={hit.Receipt.Damage} time={hit.Receipt.HitTime} xvel={hit.Receipt.XVelocity:R} yvel={hit.Receipt.YVelocity:R} fall={hit.Receipt.Fall}");
            }
            if(_crossSmoke)
            {
                var a=step.After.Left.Action;var b=step.After.Right.Action;
                _crossed|=a.X>b.X;
                var standingBefore=_crossMirror?before.Left:before.Right;var standingAfter=_crossMirror?step.After.Left:step.After.Right;
                var sa=standingAfter.Action;var sb=standingBefore.Action;
                int face=_crossMirror?-1:1,seat=_crossMirror?0:1;
                var keys=_crossMirror?input.Left:input.Right;
                if(before.Left.Action.X>before.Right.Action.X&&sb.Facing==-face&&sb.Control&&sb.State is 0 or 11 or 20)
                {
                    var cmd=_banks[seat].Commands;
                    var expected=cmd.Step(standingBefore.Commands,new(keys,face));
                    if(sa.Facing!=face||cmd.Digest(expected)!=cmd.Digest(standingAfter.Commands))
                    {GD.Print("LAB CROSS TURN INPUT DIVERGED");GetTree().Quit(8);return;}
                    _rightTurned=true;
                }
                var jumper=_crossMirror?b:a;
                if(a.X>b.X&&jumper.Facing==-face&&jumper.Control&&jumper.State==0)_leftTurned=true;
                GD.Print($"LAB CROSS {input.Frame} {a.State}:{a.X:R},{a.Y:R},f={a.Facing} {b.State}:{b.X:R},{b.Y:R},f={b.Facing} input={keys}");
            }
            if(_airPushSmoke)
            {
                var l=step.After.Left.Action;var r=step.After.Right.Action;
                var pl=before.Left.Action;var pr=before.Right.Action;
                if(l.Y<0&&r.Y<0&&pl.State==50&&pr.State==50&&l.State==50&&r.State==50&&
                   l.X<pl.X+l.VelocityX*pl.Facing&&r.X>pr.X+r.VelocityX*pr.Facing)
                    _airPushSeen=true;
                GD.Print($"LAB AIR PUSH {input.Frame} {l.X:R},{l.Y:R} {r.X:R},{r.Y:R} pushed={_airPushSeen}");
            }
            if(_projectileSmoke&&step.After.Projectiles is {} ps)
            {
                _projectileBorn|=ps.Instances.Count>0;
                _projectileCancelled|=ps.Left.Kind==SourceProjectileContactKind.Cancelled&&ps.Right.Kind==SourceProjectileContactKind.Cancelled;
            }
            _round=step.After;_status=_round.Pair.Explods.ExternalFightFx!=null?"LIVE SOURCE ROUND | COMMON FX ASSET MISSING":"LIVE SOURCE ROUND";
            foreach(var fx in (_round.Pair.Explods.ExternalFightFx??[]).Where(e=>e.Frame==input.Frame))
                GD.Print($"LAB EXTERNAL FFX REQUEST seat={fx.Seat} anim={fx.Animation} under={fx.Under} x={fx.X:R} y={fx.Y:R} (asset absent; not rendered)");
            if(_meterSmoke&&_round.Meters is {} meters)
            {
                var m=meters.Right;
                if(m.Active)
                {
                    if(!_meterSeen)GD.Print($"LAB METER LOCK {m.Phase} {_round.Right.Action.Animation} CTRL={_round.Right.Action.Control}");
                    _meterSeen=true;_meterLocked++;
                    if(_round.Right.Action.Control||_round.Right.Action.Animation!=m.Animation(_round.Right.Action.Execution.StateType))
                    {GD.Print("LAB METER pose/control mismatch");GetTree().Quit(8);return;}
                }
                if(_meterSeen&&!m.InputLocked&&_round.Right.Action.Execution.MoveType=="A")
                {
                    bool pass=_meterLocked>=(_meterGuard?80:60)&&_rollbackSteps==_smokeTick+1&&_round.WinnerSeat==null;
                    GD.Print($"LAB METER {(pass?"PASS":"FAIL")} guard={_meterGuard} tick={_smokeTick+1} locked={_meterLocked} paid={_round.Continuity!.Paid.Count} rollback={_rollbackSteps}");
                    GetTree().Quit(pass?0:9);return;
                }
                if(_smokeTick>=1800||_round.WinnerSeat!=null){GD.Print("LAB METER timeout or KO");GetTree().Quit(10);return;}
            }
            if(_round.WinnerSeat is int winner)
            {
                _status=$"KO - {_names[winner]} WINS  |  R reset";
                _blocked=true;
                if(_koSmoke)
                {
                    bool passed=winner==0&&_round.Continuity!.Life(1)==0&&_round.Continuity.Paid.Count>1&&_rollbackSteps==_smokeTick+1;
                    GD.Print($"LAB KO {(passed?"PASS":"FAIL")} tick={_smokeTick+1} paid={_round.Continuity!.Paid.Count} winner={winner} hp={_round.Continuity.Life(0)}/{_round.Continuity.Life(1)} rollback={_rollbackSteps}");
                    GetTree().Quit(passed?0:6);
                }
                QueueRedraw();
                return;
            }
            if(_smoke)
            {
                _smokeMoved|=_round.Left.Action.X!=_startX;
                _rightMoved|=_round.Right.Action.X!=_startRightX;
                _leftCrouched|=_round.Left.Action.Execution.StateType=="C";
                _rightCrouched|=_round.Right.Action.Execution.StateType=="C";
                _guarded|=_round.Ground?.Receipt.Guarded==true;
                var l=_round.Left.Action;var r=_round.Right.Action;
                _leftAir|=l.Execution.StateType=="A"&&l.Y<0;_rightAir|=r.Execution.StateType=="A"&&r.Y<0;
                _leftApex=Math.Min(_leftApex,l.Y);_rightApex=Math.Min(_rightApex,r.Y);
                _leftLanded|=_leftAir&&l.Execution.StateType=="S"&&l.Y==0&&l.Control&&l.State==0;
                _rightLanded|=_rightAir&&r.Execution.StateType=="S"&&r.Y==0&&r.Control&&r.State==0;
                if(_jumpSmoke&&(_smokeTick%5==0||_leftLanded&&(_forwardJump||_jumpAttack||_jumpHit||_rightLanded)))GD.Print($"JUMP {_smokeTick} {l.State}:{l.X:R},{l.Y:R},{l.VelocityY:R} | {r.State}:{r.X:R},{r.Y:R},{r.VelocityY:R}");
                _smokeAttack|=_round.Left.Action.Execution.MoveType=="A";
                _smokePaid=_round.Continuity?.Paid.Count??0;
                _smokeRecovered|=_smokePaid>0&&_round.Ground?.Recovered==true;
                _smokeTick++;
                if(_helperWaveSmoke)
                {
                    int id=_helperWaveStrong?1010:1000;
                    var h=_round.Pair.Helpers?.Instances.SingleOrDefault(h=>h.Birth.SourceId==id&&h.Birth.Seat==0&&h.Birth.Phase==0);
                    if(h!=null&&!_helperWaveBorn){_helperWaveBorn=true;_helperWaveNativeId=h.Birth.NativeId;GD.Print($"LAB HELPER BIRTH native={h.Birth.NativeId} id={id} state={h.Cursor.State} vx={h.Cursor.VelocityX:R}");}
                    if(h?.Cursor.ActiveHit is {} active&&!_helperWaveArmed){_helperWaveArmed=true;GD.Print($"LAB HELPER ARMED line={active.Line}");}
                    if(_helperWaveWhiff&&_helperWaveBorn&&_helperWaveArmed&&h==null&&l.State==0&&r.State==0||_smokeTick>=150)
                    {
                        bool pass=_helperWaveWhiff&&_helperWaveBorn&&_helperWaveArmed&&h==null&&l.State==0&&r.State==0&&_smokePaid==0&&_rollbackSteps==_smokeTick;
                        GD.Print($"LAB HELPER WHIFF {(pass?"PASS":"FAIL")} ticks={_smokeTick} rollback={_rollbackSteps}");GetTree().Quit(pass?0:12);return;
                    }
                    QueueRedraw();return;
                }
                if(_reversalSmoke||_antiwaveSmoke)
                {
                    int reversals=_round.Continuity?.Reversals?.Count??0,cancels=_round.Projectiles?.RootCancels?.Count??0;
                    bool observed=_reversalSmoke?reversals==1:cancels==1;
                    if((_smokeTick>20&&observed&&l.State==0&&r.State==0&&(_round.Projectiles?.Instances.Count is null or 0))||_smokeTick>=(_reversalSmoke?300:160))
                    {
                        bool pass=observed&&l.State==0&&r.State==0&&l.Control&&r.Control&&_rollbackSteps==_smokeTick&&
                            (_antiwaveSmoke?_smokePaid==0:_smokePaid==1&&_smokeRecovered&&_round.Pair.Explods.ExternalFightFx?.Count==2);
                        GD.Print($"LAB COUNTER {(pass?"PASS":"FAIL")} reversal={reversals} antiwave={cancels} ticks={_smokeTick} paid={_smokePaid} rollback={_rollbackSteps}");
                        GetTree().Quit(pass?0:11);return;
                    }
                }
                if(_koSmoke&&_smokeTick>=1800){GD.Print("LAB KO timeout");GetTree().Quit(7);return;}
                if(!_koSmoke&&!_meterSmoke&&!_reversalSmoke&&!_antiwaveSmoke&&_projectileSmoke&&(_projectileBorn&&_round.Projectiles?.Instances.Count==0&&l.State==0&&r.State==0||_smokeTick>=180)||_specialSmoke&&(_smokePaid==3&&_smokeRecovered&&l.State==0&&r.State==0||_smokeTick>=120)||_airReceiver&&(_rightLanded&&_smokeRecovered||_smokeTick>=(_fallSmoke?300:125))||_crossSmoke&&(_leftTurned&&(!_crossHit||_smokeRecovered)||_smokeTick>=150)||_airPushSmoke&&(_leftLanded&&_rightLanded||_smokeTick>=100)||!_airPushSmoke&&!_crossSmoke&&!_airReceiver&&_jumpSmoke&&(_leftLanded&&(_forwardJump||_jumpAttack||_jumpHit||_rightLanded)&&(!_jumpHit||_smokeRecovered)||_smokeTick>=100)||_startupSmoke&&_smokeTick>=12||_movementSmoke&&_smokeTick>=34||(_guardSmoke||_basicSmoke)&&(_smokeRecovered||_smokeTick>=90)||!_projectileSmoke&&!_specialSmoke&&!_startupSmoke&&!_movementSmoke&&!_guardSmoke&&!_basicSmoke&&!_jumpSmoke&&_smokeTick>=50)
                {
                    var wire=SourceImportedRoundCheckpoint.Capture(_round);
                    bool replay=SourceImportedRoundCheckpoint.Capture(SourceImportedRoundCheckpoint.Restore(wire)).SequenceEqual(wire);
                    GD.Print($"LAB SMOKE {_smokeTick} ticks keyboard moved={_smokeMoved}/{_rightMoved} crouched={_leftCrouched}/{_rightCrouched} attack={_smokeAttack} paid={_smokePaid} guarded={_guarded} recovered={_smokeRecovered} checkpoint={replay} drawCalls={_draws}");
                    if(_jumpSmoke)GD.Print($"LAB JUMP {_smokeTick} air={_leftAir}/{_rightAir} landed={_leftLanded}/{_rightLanded} apex={_leftApex:R}/{_rightApex:R} delta={_round.Left.Action.X-_startX:R} attack={_smokeAttack} paid={_smokePaid} recovery={_smokeRecovered} checkpoint={replay}");
                    if(_airReceiver)GD.Print($"LAB AIR RECEIVER rollback={_rollbackSteps} states={string.Join(",",_receiverStates.Order())}");
                    if(_fallSmoke)GD.Print($"LAB FALL down={_fallDownFrames}/{_fallDownExpected} impact={_groundImpactSeen}");
                    bool pass=_projectileSmoke?_projectileBorn&&_round.Projectiles?.Instances.Count==0&&l.State==0&&r.State==0&&(_projectileClash?_projectileCancelled&&_smokePaid==0:_smokePaid==1&&_smokeRecovered&&_round.Continuity!.Paid[0].Receipt.ProjectileInstance!=null&&_guarded==_projectileGuard)&&_rollbackSteps==_smokeTick:_specialSmoke?_smokePaid==3&&_smokeRecovered&&l.State==0&&r.State==0&&_round.Continuity!.Paid.All(x=>x.Receipt.AttackerState==1300&&x.Receipt.Guarded==_specialGuard)&&_round.Continuity.Paid.Skip(1).All(x=>x.ComboHit!=_specialGuard)&&_rollbackSteps==_smokeTick:_airPushSmoke?_airPushSeen&&_leftLanded&&_rightLanded&&_smokePaid==0&&_rollbackSteps==_smokeTick:_crossSmoke?_crossed&&_rightTurned&&_leftTurned&&(_crossMirror?_rightLanded:_leftLanded)&&_crossInput&&(_crossHit?_smokePaid==1&&_smokeRecovered:_smokePaid==0)&&_rollbackSteps==_smokeTick:_airReceiver?_rightAir&&_rightLanded&&_smokePaid==1&&_smokeRecovered&&_receiverStates.Contains(_groundLaunch?5000:5020)&&(_borrowedSmoke?_borrowedSeen&&_borrowedReturned&&_receiverStates.Contains(290)&&_receiverStates.Contains(291)&&_receiverStates.Contains(293):_receiverStates.Contains(5030)&&(_ukemiSmoke&&!_denyUkemi?_ukemiSent&&_receiverStates.Contains(_ukemiGround?5201:5210)&&!_receiverStates.Contains(5110):_fallSmoke?new[]{5050,5100,5101,5110,5120}.All(_receiverStates.Contains)&&_fallDownFrames==Math.Max(1,_fallDownExpected)&&_groundImpactSeen&&(!_denyUkemi||_ukemiSent):_receiverStates.Contains(5040)))&&_rollbackSteps==_smokeTick&&(!_anonymousSmoke||_anonymousSeen)&&(!_pushSmoke||_pushDisabledSeen)&&(!_airBackSmoke||_airBackPressed&&!_guarded):_jumpSmoke?_leftAir&&_leftLanded&&(_jumpHit?_smokeAttack&&_smokePaid==1&&_smokeRecovered&&(!_airGroundGuard||_guarded):_jumpAttack?_smokeAttack&&_smokePaid==0:_forwardJump?_round.Left.Action.X>_startX:_rightAir&&_rightLanded):_startupSmoke?_smokePaid==0:_movementSmoke?_smokeMoved&&_rightMoved&&_leftCrouched&&_rightCrouched&&_round.Left.Action.Execution.StateType=="S"&&_round.Right.Action.Execution.StateType=="S":_guardSmoke?_smokePaid==1&&_guarded&&_smokeRecovered&&(!_lowGuard||_rightCrouched):_basicSmoke?_smokePaid==1&&_smokeAttack&&_smokeRecovered:_smokeMoved&&_smokeAttack&&_smokePaid==1&&_smokeRecovered;
                    GetTree().Quit(replay&&pass?0:4);
                }
            }
        }
        QueueRedraw();
    }
    private const float Unit=2.25f;
    private static Vector2 Screen(float x,float y)=>new(480+x*Unit,430+y*Unit);
    private bool DrawPose(int seat,SourceActionElement a,Vector2 origin,int facing,float scaleX=1,float scaleY=1)
    {
        if(a.Group<0||a.Image<0)return true;
        if(!_art[seat].Sprites.TryGetValue((a.Group,a.Image),out var sprite))
        {
            if(_missingSprites.Add((seat,a.Group,a.Image)))GD.Print($"LAB SOURCE BLANK {seat}:{a.Group},{a.Image} (native missing sprite)");
            return true;
        }
        bool flipX=a.Flip.Contains('H',StringComparison.OrdinalIgnoreCase),flipY=a.Flip.Contains('V',StringComparison.OrdinalIgnoreCase);
        float fx=facing*(flipX?-1:1),fy=flipY?-1:1;
        float sx=Unit*a.Appearance.ScaleX*scaleX,sy=Unit*a.Appearance.ScaleY*scaleY;
        DrawSetTransform(origin+new Vector2(facing*a.X*Unit*scaleX,a.Y*Unit*scaleY),-a.Appearance.Angle*Mathf.Pi/180,new(fx*sx,fy*sy));
        DrawTextureRectRegion(_art[seat].Pages[sprite.Page],new Rect2(-sprite.AxisX,-sprite.AxisY,sprite.W,sprite.H),new Rect2(sprite.X,sprite.Y,sprite.W,sprite.H));
        DrawSetTransform(Vector2.Zero);return true;
    }
    private void Effect(SourceExplodInstance effect)
    {
        if(effect.RootVisual is not {} visual)return;
        int seat=effect.Owner.Seat;
        var frame=_banks[seat].Actions.ReadAir(effect.Animation,effect.AnimationTick).Pose.Frame;
        int facing=effect.Facing==Facing.Right?1:-1;
        float x=effect.FloatAnchor is {} f?f.WorldX(effect.OffsetX,effect.AnchorFacing):(float)effect.X.ToDouble();
        float y=effect.FloatAnchor is {} g?-g.WorldY(effect.OffsetY):-(float)effect.Y.ToDouble();
        var position=visual.Screen?new Vector2((visual.ScreenRight?840:120)+visual.X*Unit,visual.Y*Unit):Screen(x,y);
        DrawPose(seat,frame,position,facing,visual.ScaleX,visual.ScaleY);
    }
    private void Fighter(int seat,SourceActionCursor actor,bool debug=true)
    {
        var a=_banks[seat].Actions.ReadCursorAir(actor,_banks[1-seat].Actions).Pose.Frame;
        int face=actor.Facing;
        int visualSeat=actor.BorrowedAnimation is {} borrowed&&borrowed.Owner!=_banks[seat].Actions.Identity?1-seat:seat;
        if(!DrawPose(visualSeat,a,Screen(actor.X,actor.Y),face))return;
        if(_debug&&debug)
        {
            void Boxes(IReadOnlyList<SourceActionBox> boxes,Color color)
            {
                foreach(var b in boxes)
                {
                    float left=face==1?b.Left:-b.Right;
                    var r=new Rect2(Screen(actor.X+left,actor.Y+b.Top),new Vector2((b.Right-b.Left)*Unit,(b.Bottom-b.Top)*Unit));
                    DrawRect(r,color,false,1.5f);
                }
            }
            Boxes(a.Hurt,Colors.Cyan);Boxes(a.Attack,Colors.Red);
            if(a.ThrowAttack!=null)Boxes(a.ThrowAttack,Colors.Magenta);
            if(a.ThrowHurt!=null)Boxes(a.ThrowHurt,Colors.MediumPurple);
            if(a.Guard!=null)Boxes(a.Guard,Colors.DodgerBlue);
            if(a.GuardPoint!=null)Boxes(a.GuardPoint,Colors.Gold);
            if(a.Reversal!=null)Boxes(a.Reversal,Colors.LimeGreen);
            if(a.ProjectileCancel!=null)Boxes(a.ProjectileCancel,Colors.Orange);
        }
    }
    public override void _Draw()
    {
        _draws++;
        DrawRect(new Rect2(0,0,960,540),new Color("#16202f"));
        DrawRect(new Rect2(0,430,960,110),new Color("#31445c"));
        DrawLine(Screen(-160,0),Screen(160,0),new Color("#93b4d4"),2);
        for(int i=-160;i<=160;i+=20)DrawLine(Screen(i,0),Screen(i,6),new Color("#93b4d4"));
        var font=ThemeDB.FallbackFont;
        if(_round!=null)
        {
            foreach(var e in _round.Pair.Explods.Instances.Where(e=>e.RootVisual is {OnTop:false,SpritePriority:<0}))Effect(e);
            Fighter(0,_round.Left.Action);Fighter(1,_round.Right.Action);
            foreach(var h in _round.Pair.Helpers?.Instances??[])Fighter(h.Birth.Seat,h.Cursor,false);
            foreach(var p in _round.Projectiles?.Instances??[])
            {
                var bank=_banks[p.DefinitionSeat].Actions;
                var pose=bank.ReadAir(p.Animation,p.Clock).Pose.Frame;
                DrawPose(p.DefinitionSeat,pose,Screen(p.X,p.Y),p.Facing,bank.Profile.ScaleX,bank.Profile.ScaleY);
                if(_debug)
                {
                    void WaveBoxes(IReadOnlyList<SourceActionBox> boxes,Color color)
                    {
                        foreach(var b in boxes)
                        {
                            float x=p.Facing==1?b.Left:-b.Right;
                            DrawRect(new Rect2(Screen(p.X+x,p.Y+b.Top),new Vector2((b.Right-b.Left)*Unit,(b.Bottom-b.Top)*Unit)),color,false,1.5f);
                        }
                    }
                    WaveBoxes(pose.Attack,Colors.Red);WaveBoxes(pose.Hurt,Colors.Cyan);
                    WaveBoxes(pose.ProjectileClash??pose.Attack,Colors.MediumVioletRed);
                    WaveBoxes(pose.ProjectileCancelHurt??pose.Hurt,Colors.Orange);
                }
            }
            foreach(var e in _round.Pair.Explods.Instances.Where(e=>e.RootVisual is {} v&&(v.OnTop||v.SpritePriority>=0)))Effect(e);
            var actors=new[]{_round.Left.Action,_round.Right.Action};
            for(int i=0;i<2;i++)
            {
                float x=i==0?48:540;
                float max=_banks[i].Actions.Profile.Life;
                float life=_round.Continuity?.Life(i)??max;
                DrawString(font,new(x,40),_names[i],fontSize:22);
                DrawRect(new Rect2(x,52,372,18),Colors.DarkSlateGray);
                DrawRect(new Rect2(x,52,372*Math.Clamp(life/max,0,1),18),new Color("#46d19a"));
                if(_round.Meters?.At(i) is {} meter)
                {
                    void Bar(float y,int amount,int limit,Color color,string label)
                    {
                        DrawRect(new Rect2(x,y,372,10),Colors.DarkSlateGray);
                        if(limit>0)DrawRect(new Rect2(x,y,372*Math.Clamp((float)amount/limit,0,1),10),color);
                        DrawString(font,new(x+4,y+9),$"{label} {amount}/{limit}",fontSize:11,modulate:Colors.White);
                    }
                    Bar(74,meter.Dizzy,meter.DizzyMax,new Color("#d8a343"),"DIZZY");
                    Bar(87,meter.Guard,meter.GuardMax,new Color("#578cdd"),"GUARD");
                    if(meter.InputLocked)DrawString(font,new(x,130),$"{meter.Phase.ToString().ToUpperInvariant()} {meter.Remaining}",fontSize:18,modulate:Colors.Orange);
                }
                DrawString(font,new(x,110),$"HP {life}/{max}   POWER {actors[i].Power}   STATE {actors[i].State}",fontSize:15);
            }
            DrawString(font,new(355,147),$"FRAME {_round.Left.Action.Frame}   CONTACT {_round.Continuity?.Paid.Count??0}",fontSize:15);
            DrawString(font,new(355,170),_metered?"METERED COMBAT":"COMBAT (meters off)",fontSize:14,modulate:Colors.LightSkyBlue);
            if(_round.ThrowCapture!=null)DrawString(font,new(400,191),"THROW CAPTURE",fontSize:15,modulate:Colors.MediumPurple);
            if(_round.Trade!=null)DrawString(font,new(400,191),"DUAL CONTACT",fontSize:15,modulate:Colors.Gold);
        }
        DrawString(font,new(24,475),_status.Length>130?_status[..130]:_status,fontSize:15,modulate:_round?.WinnerSeat!=null?Colors.Gold:_blocked?Colors.OrangeRed:Colors.White);
        DrawString(font,new(24,502),"P1 WASD + JKL/UIO   P2 arrows + numpad 123/456    R reset   Ctrl/F1 boxes",fontSize:16);
        DrawString(font,new(24,524),_embedded?"Esc return to menu   Unsupported source stops; R restart.":"F2 P1 role   F3 P2 role   F4 metered/combat (new round)   Unsupported source stops; R restart.",fontSize:13);
    }
}

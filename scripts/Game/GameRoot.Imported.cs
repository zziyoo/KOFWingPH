using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private ImportedRosterCatalog? _importedCatalog;
    private ImportedBattleView? _importedRound;
    private readonly int[] _importedIndices=[0,1];
    private readonly bool[] _importedReady=[false,false];
    private readonly Dictionary<string,Texture2D?> _importedPortraits=new();
    private bool _sourceMatch;
    internal bool SourceRosterActive=>_sourceMatch;
    private string _importedError="";
    private void OpenImportedCatalog()
    {
        if(ResourcePolicy.DisablePacks)return;
        ImportedRosterCatalog? TryCatalog(string path)
        {
            if(!System.IO.File.Exists(Path.Combine(path,"imported-roster.json")))return null;
            try{return ImportedRosterCatalog.Open(path);}
            catch(Exception e){GD.PushWarning("[ImportedRoster] "+e.Message);return null;}
        }
        var path=ArgString("--ui-imported-data");
        if(path!=null)_importedCatalog=TryCatalog(path);
        else
        {
            var user=TryCatalog(ProjectSettings.GlobalizePath("user://wingph-imports"));
            var bundled=OS.HasFeature("editor")?null:TryCatalog(Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!,"wingph-imports"));
            _importedCatalog=ImportedRosterCatalog.PreferDefault(user,bundled);
        }
        if(_importedCatalog!=null)GD.Print($"[ImportedRoster] entries={_importedCatalog.Entries.Count}");
    }
    private void BeginSourceMatch(MatchMode mode)
    {
        _sourceMatch=true;_mode=mode;
        _stageIndex=mode==MatchMode.Training?DefaultStageIndex(_trainingStages,"interactive-training"):DefaultStageIndex(_versusStages,"wing-twin-dragon-tower");
        _importedIndices[0]=0;_importedIndices[1]=Math.Min(1,_importedCatalog!.Entries.Count-1);
        _importedReady[0]=_importedReady[1]=false;_importedError="";
        _audio.PlayBgm(ExternalResources.Bgm("select","res://data/audio/bgm/select.mp3"),loop:false);
        Go(Screen.CharacterSelect);
    }
    private void ToggleSourceRoster()
    {
        if(_mode is not (MatchMode.Duel or MatchMode.Training)||_screen!=Screen.CharacterSelect||_importedCatalog==null)return;
        _sourceMatch=!_sourceMatch;
        _importedReady[0]=_importedReady[1]=false;_p1Ready=_p2Ready=false;_importedError="";
        _audio.Move();Rebuild();
    }
    private void AddSourceRosterToggle()
    {
        if(_mode is not (MatchMode.Duel or MatchMode.Training)||_importedCatalog==null)return;
        var toggle=new Button{Text=_sourceMatch?(L10n.Chinese?"原有阵容 (Tab)":"Original roster (Tab)"):(L10n.Chinese?"新角色阵容 (Tab)":"New roster (Tab)"),
            Position=new(495,600),Size=new(290,44)};
        toggle.Pressed+=ToggleSourceRoster;_ui.AddChild(toggle);
    }
    private ImportedRosterCatalog.Entry SourceEntry(int seat)=>_importedCatalog!.Entries[_importedIndices[seat]];
    private string SourceName(int seat)=>L10n.Chinese?SourceEntry(seat).DisplayNameZh:SourceEntry(seat).DisplayName;
    private Texture2D? SourcePortrait(int seat)
    {
        var entry=SourceEntry(seat);
        if(_importedPortraits.TryGetValue(entry.Id,out var result))return result;
        try
        {
            var loaded=_importedCatalog!.Load(entry.Id);
            var idle=loaded.Program.Actions.ReadAir(0,0).Pose.Frame;
            var sprite=loaded.Sprites.TryGetValue((9000,1),out var big)?big:
                loaded.Sprites.TryGetValue((9000,0),out var small)?small:loaded.Sprites[(idle.Group,idle.Image)];
            using var page=new Image();
            if(page.LoadPngFromBuffer(loaded.Atlases[sprite.Page].ToArray())!=Error.Ok)
                throw new InvalidDataException("Invalid portrait atlas.");
            using var crop=page.GetRegion(new(sprite.X,sprite.Y,sprite.Width,sprite.Height));
            result=ImageTexture.CreateFromImage(crop);
        }
        catch(Exception e){GD.PushWarning("[ImportedPortrait] "+e.Message);}
        _importedPortraits[entry.Id]=result;return result;
    }
    private void AddSourcePortrait(Control parent,int seat,Rect2 rect)
    {
        parent.AddChild(new TextureRect{Position=rect.Position,Size=rect.Size,Texture=SourcePortrait(seat),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter=Control.MouseFilterEnum.Ignore,FlipH=seat==1});
    }
    private void BuildSourcePicker()
    {
        _backdrop.Dimmed=true;_backdrop.Art=LoadTex("res://data/ui/wing/select-brush.png");_backdrop.ArtOpacity=.55f;
        AddCentered(L10n.T("select.fighter"),38,46,_extra,Colors.White);
        AddCentered(L10n.T(_mode==MatchMode.Training?"select.practice":"select.pvp"),94,18,_bold,GameUi.Gold);
        if(_mode==MatchMode.Training)AddCentered(L10n.T("select.practiceHelp"),118,14,_regular,GameUi.Muted);
        for(int seat=0;seat<2;seat++)
        {
            int s=seat;float x=seat==0?36:814;
            var panel=AddPanel(new Rect2(x,146,430,356),GameUi.Panel,_importedReady[seat]?GameUi.Gold:new Color(1,1,1,.18f),12);
            AddLabel(panel,seat==1&&_mode==MatchMode.Training?L10n.T("versus.dummy"):$"P{seat+1}",new(22,14),new(170,30),18,_bold,GameUi.Muted);
            AddLabel(panel,_importedReady[seat]?L10n.T("select.ready"):L10n.T("select.choosing"),new(240,14),new(168,30),18,_extra,GameUi.Gold,HorizontalAlignment.Right);
            AddSourcePortrait(panel,seat,new(22,52,180,216));
            AddLabel(panel,SourceName(seat),new(218,58),new(188,44),30,_extra,Colors.White);
            AddLabel(panel,$"{_importedIndices[seat]+1}/{_importedCatalog!.Entries.Count}",new(218,111),new(188,32),19,_regular,GameUi.Muted);
            Button prev=new(){Text="◀",Position=new(22,288),Size=new(96,46)};
            Button next=new(){Text="▶",Position=new(312,288),Size=new(96,46)};
            Button ok=new(){Text=_importedReady[seat]?L10n.T("select.ready"):(L10n.Chinese?"确定":"Confirm"),Position=new(128,288),Size=new(174,46)};
            prev.Pressed+=()=>MoveSource(s,-1);next.Pressed+=()=>MoveSource(s,1);ok.Pressed+=()=>ConfirmSource(s);
            panel.AddChild(prev);panel.AddChild(next);panel.AddChild(ok);
        }
        AddLabel(_ui,"VS",new(580,286),new(120,60),48,_extra,GameUi.Accent,HorizontalAlignment.Center);
        AddSourceRosterToggle();
        AddCentered(L10n.T("select.back"),664,14,_regular,GameUi.Muted);
        if(_importedError.Length>0)AddCentered(_importedError,585,16,_regular,Colors.OrangeRed);
    }
    private void MoveSource(int seat,int step)
    {
        if(seat<0||seat>1||_importedCatalog==null)return;
        _importedIndices[seat]=Wrap(_importedIndices[seat]+step,_importedCatalog.Entries.Count);
        _importedReady[seat]=false;_audio.Move();Rebuild();
    }
    private void SourceSelectInput(MenuInput input)
    {
        int seat=_mode==MatchMode.Training&&input.Seat==0&&_importedReady[0]?1:input.Seat;
        switch(input.Command)
        {
            case MenuCommand.Left:case MenuCommand.Up:MoveSource(seat,-1);break;
            case MenuCommand.Right:case MenuCommand.Down:MoveSource(seat,1);break;
            case MenuCommand.Confirm:ConfirmSource(seat);break;
            case MenuCommand.Back:case MenuCommand.Pause:ShowMainMenu();break;
        }
    }
    private void ConfirmSource(int seat)
    {
        if(seat<0||seat>1)return;
        _importedReady[seat]=true;_audio.Confirm();
        if(_importedReady.All(x=>x)){Go(Screen.StageSelect);return;}
        Rebuild();
    }
    private void BuildSourceVersus()
    {
        _backdrop.Dimmed=true;_backdrop.Art=LoadTex("res://data/ui/wing/title-galaxy.png");_backdrop.ArtOpacity=.68f;
        for(int i=0;i<2;i++)
        {
            var panel=AddPanel(new Rect2(i==0?70:740,96,470,530),GameUi.Panel,new Color(1,1,1,.14f),14);
            AddSourcePortrait(panel,i,new(68,44,334,366));
            AddLabel(panel,SourceName(i),new(26,424),new(418,52),34,_extra,Colors.White,HorizontalAlignment.Center);
        }
        AddLabel(_ui,"VS",new(540,270),new(200,120),82,_extra,GameUi.Accent,HorizontalAlignment.Center);
        AddCentered(L10n.StageName(Stage.StageId,Stage.DisplayName),630,26,_bold,GameUi.Gold);
    }
    private void StartSourceBattle()
    {
        try
        {
            FreeBattle();
            var left=_importedCatalog!.Load(SourceEntry(0).Id);
            var right=_importedCatalog.Load(SourceEntry(1).Id);
            _importedRound=new ImportedBattleView(left,right,Stage,_bindings,_bold,
                ArgInt("--ui-round-time",_settings.RoundTimeSeconds),ArgInt("--ui-rounds",_settings.RoundsToWin),
                _settings.MaxRounds,ShowMainMenu,ReselectSourceFighters,path=>_audio.Sfx(path),_mode==MatchMode.Training,HasArg("--ui-imported-playability-smoke")){Name="ImportedBattle",Scale=new(1280f/960,720f/540)};
            _menu.ReleaseAll();_screen=Screen.Battle;_screenEpoch++;
            _ui.Visible=false;_backdrop.Visible=false;_hud.Visible=false;
            AddChild(_importedRound);
            _audio.PlayBgm(ExternalResources.BattleBgm(Stage));
            GD.Print($"[MvpScreen] Battle\n[ImportedMatch] {SourceEntry(0).Id}/{SourceEntry(1).Id} stage={Stage.StageId}");
        }
        catch(Exception e)
        {
            FreeBattle();_importedReady[0]=_importedReady[1]=false;_importedError=e.Message;
            GD.PushError("[ImportedMatch] "+e);Go(Screen.CharacterSelect);
        }
    }
    private void ReselectSourceFighters()
    {
        var mode=_mode;FreeBattle();BeginSourceMatch(mode);
    }
    private void FreeSourceBattle()
    {
        if(_importedRound==null)return;
        if(_importedRound.IsInsideTree())RemoveChild(_importedRound);
        _importedRound.QueueFree();_importedRound=null;
    }
    // Automated regression enters through the same standard versus menu as a player.
    private async Task RunImportedSmoke()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ShowMainMenu();
            if(MainMenuIndex("menu.imported")>=0)throw new InvalidOperationException("Separate imported test menu is still exposed.");
            int menu=MainMenuIndex("menu.pvp");
            if(_importedCatalog==null)
            {
                _mainIndex=menu;ConfirmMain();
                if(_sourceMatch||_screen!=Screen.CharacterSelect)throw new InvalidOperationException("No-pack changed regular roster.");
                GD.Print("IMPORTED SHELL NO-PACK PASS");GetTree().Quit();return;
            }
            for(int pair=0;pair<_importedCatalog.Entries.Count;pair++)
            {
                _mainIndex=menu;ConfirmMain();
                if(_screen!=Screen.CharacterSelect||!_sourceMatch)throw new InvalidOperationException("Standard picker did not open source roster.");
                if(pair==0){ToggleSourceRoster();if(_sourceMatch)throw new InvalidOperationException("Original roster unavailable.");ToggleSourceRoster();if(!_sourceMatch)throw new InvalidOperationException("New roster unavailable.");}
                for(int i=0;i<pair;i++){SourceSelectInput(new(MenuCommand.Right,0));SourceSelectInput(new(MenuCommand.Right,1));}
                SourceSelectInput(new(MenuCommand.Confirm,0));SourceSelectInput(new(MenuCommand.Confirm,1));
                if(_screen!=Screen.StageSelect)throw new InvalidOperationException("Standard stage selection not opened.");
                Confirm();
                if(_screen!=Screen.Versus)throw new InvalidOperationException("Standard VS not opened.");
                for(int i=0;i<360&&_screen==Screen.Versus;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_screen!=Screen.Battle||_importedRound==null)throw new InvalidOperationException("Round not opened: "+_importedError);
                if(_backdrop.Visible||_ui.Visible||!_importedRound.StageReady)throw new InvalidOperationException("Battle is covered or stage is missing.");
                var initial=_importedRound.Probe();
                void KeyEvent(Key k,bool down){Input.ParseInputEvent(new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=down});Input.FlushBufferedEvents();}
                Key move=_bindings.Keys(0,FightAction.Right)[0];KeyEvent(move,true);
                for(int i=0;i<18;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                KeyEvent(move,false);
                var advanced=_importedRound.Probe();
                if(advanced.Blocked||advanced.Frame<=initial.Frame||advanced.X<=initial.X)
                    throw new InvalidOperationException($"No live keyboard advancement {initial} -> {advanced}");
                if(pair==0)
                {
                    KeyEvent(move,true);
                    for(int i=0;i<22;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    KeyEvent(move,false);
                    int paid=_importedRound.PaidContacts;
                    Key attack=_bindings.Keys(0,FightAction.LightPunch)[0];KeyEvent(attack,true);
                    for(int i=0;i<48;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    KeyEvent(attack,false);
                    if(_importedRound.Probe().Blocked||_importedRound.PaidContacts<=paid)
                        throw new InvalidOperationException("Native match failed to settle a real attack from configured keyboard.");
                    GD.Print("[ImportedMatch] real keyboard contact PASS");
                }
                if(pair==0&&DisplayServer.GetName()!="headless"&&ArgString("--ui-imported-shot") is {} shot)
                {
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var capture=GetViewport().GetTexture().GetImage();
                    if(capture.SavePng(shot)!=Error.Ok)throw new InvalidOperationException("Screenshot capture failed.");
                }
                KeyEvent(Key.Escape,true);KeyEvent(Key.Escape,false);
                if(!_importedRound.IsPaused)throw new InvalidOperationException("Pause not opened.");
                KeyEvent(Key.Down,true);KeyEvent(Key.Down,false);KeyEvent(Key.Down,true);KeyEvent(Key.Down,false);
                KeyEvent(Key.Enter,true);KeyEvent(Key.Enter,false);
                for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(_screen!=Screen.MainMenu||_importedRound!=null||!_backdrop.Visible)throw new InvalidOperationException("Return to main menu failed.");
                GD.Print($"IMPORTED SHELL PAIR PASS pair={pair} frame={advanced.Frame} move={advanced.X-initial.X:F2}");
            }
            GD.Print($"IMPORTED SHELL PASS entries={_importedCatalog.Entries.Count}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("IMPORTED SHELL FAIL "+e);GetTree().Quit(7);}
    }
    // Normal-menu acceptance: each new role must jump, land and retain the original
    // fixed training lens. Captured core timing excludes drawing and startup.
    private async Task RunImportedPlayabilitySmoke()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);ShowMainMenu();
            if(_importedCatalog==null)throw new InvalidOperationException("Missing source data.");
            for(int n=0;n<_importedCatalog.Entries.Count;n++)
            {
                _mainIndex=MainMenuIndex("menu.practice");ConfirmMain();
                if(!_sourceMatch||_screen!=Screen.CharacterSelect)throw new InvalidOperationException("Normal practice picker missing.");
                for(int i=0;i<n;i++)SourceSelectInput(new(MenuCommand.Right,0));
                SourceSelectInput(new(MenuCommand.Confirm,0));
                int rival=Math.Min(4,_importedCatalog.Entries.Count-1);
                for(int i=1;i<rival;i++)SourceSelectInput(new(MenuCommand.Right,0));
                SourceSelectInput(new(MenuCommand.Confirm,0));Confirm();
                for(int i=0;i<360&&_screen==Screen.Versus;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound==null||_screen!=Screen.Battle||!_importedRound.StageReady)throw new InvalidOperationException("Native practice not opened.");
                void KeyEvent(Key key,bool down){Input.ParseInputEvent(new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=down});Input.FlushBufferedEvents();}
                void Tap(Key key){KeyEvent(key,true);KeyEvent(key,false);}
                var up=_bindings.Keys(0,FightAction.Up)[0];var down=_bindings.Keys(0,FightAction.Down)[0];
                var front=_bindings.Keys(0,FightAction.Right)[0];var back=_bindings.Keys(0,FightAction.Left)[0];
                async Task Frames(int count){for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
                await Frames(4);var lens=_importedRound.PlayabilityProbe();
                if(Math.Abs(lens.Unit-960f/456)>0.01||Math.Abs(lens.Ground-486)>0.01||Math.Abs(lens.Camera)>0.01)throw new InvalidOperationException("Training map lens differs from normal game.");
                foreach(int direction in new[]{0,1,-1})
                {
                    Tap(Key.Escape);Tap(Key.Down);Tap(Key.Down);Tap(Key.Enter);await Frames(12);
                    if(direction!=0){KeyEvent(down,true);await Frames(7);KeyEvent(down,false);await Frames(1);KeyEvent(direction==1?front:back,true);}
                    KeyEvent(up,true);await Frames(5);KeyEvent(up,false);
                    if(direction!=0)KeyEvent(direction==1?front:back,false);
                    bool jumped=false;
                    for(int i=0;i<100;i++)
                    {
                        await Frames(1);var state=_importedRound.PlayabilityProbe();
                        if(state.Blocked)throw new InvalidOperationException($"Source jump interrupted role={n} direction={direction} frame={state.Frame}");
                        jumped|=state.Y<-.1f;
                        if(state.Unit!=lens.Unit||state.Ground!=lens.Ground||state.Camera!=lens.Camera)throw new InvalidOperationException("Training map lens drift.");
                    }
                    if(!jumped||Math.Abs(_importedRound.PlayabilityProbe().Y)>0.01)throw new InvalidOperationException("Jump or landing not reached.");
                }
                var timing=_importedRound.PlayabilityTiming();
                GD.Print($"IMPORTED PLAYABILITY PASS role={n} jump=3 coreMedianMs={timing.Median:F2} coreP95Ms={timing.P95:F2} samples={timing.Samples}");
                ShowMainMenu();await Frames(2);
            }
            GD.Print($"IMPORTED PLAYABILITY ALL PASS entries={_importedCatalog.Entries.Count}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("IMPORTED PLAYABILITY FAIL "+e);GetTree().Quit(7);}
    }
    // Tests the real practice menu; no debug-only picker.
    private async Task RunImportedPracticeSmoke()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ShowMainMenu();_mainIndex=MainMenuIndex("menu.practice");ConfirmMain();
            if(_screen!=Screen.CharacterSelect||_mode!=MatchMode.Training)
                throw new InvalidOperationException("Normal practice picker not reached.");
            if(_importedCatalog==null)
            {
                if(_sourceMatch)throw new InvalidOperationException("No-pack practice opened the imported roster.");
                GD.Print("IMPORTED PRACTICE NO-PACK PASS");GetTree().Quit();return;
            }
            if(!_sourceMatch)throw new InvalidOperationException("Normal practice did not open the source roster.");
            if(ArgString("--ui-imported-older-data") is {} oldPath)
            {
                var old=ImportedRosterCatalog.Open(oldPath);
                if(!ReferenceEquals(ImportedRosterCatalog.PreferDefault(old,_importedCatalog),_importedCatalog)||
                   !ReferenceEquals(ImportedRosterCatalog.PreferDefault(_importedCatalog,old),_importedCatalog))
                    throw new InvalidOperationException("Exact preceding catalog did not upgrade safely.");
                if(ArgString("--ui-imported-custom-data") is {} customPath)
                {
                    var custom=ImportedRosterCatalog.Open(customPath);
                    if(!ReferenceEquals(ImportedRosterCatalog.PreferDefault(custom,_importedCatalog),custom))
                        throw new InvalidOperationException("A custom user catalog was overridden.");
                }
                GD.Print("IMPORTED CATALOG UPGRADE PASS");
            }
            for(int n=0;n<_importedCatalog.Entries.Count;n++)
            {
                if(n>0){_mainIndex=MainMenuIndex("menu.practice");ConfirmMain();}
                if(n==0){ToggleSourceRoster();if(_sourceMatch)throw new InvalidOperationException("Original training roster inaccessible.");ToggleSourceRoster();}
                for(int j=0;j<n;j++)SourceSelectInput(new(MenuCommand.Right,0));
                SourceSelectInput(new(MenuCommand.Confirm,0));
                for(int j=0;j<n;j++)SourceSelectInput(new(MenuCommand.Right,0));
                SourceSelectInput(new(MenuCommand.Confirm,0));
                if(_screen!=Screen.StageSelect||_mode!=MatchMode.Training)throw new InvalidOperationException("Training P1 sequential selection failed.");
                Confirm();
                for(int i=0;i<360&&_screen==Screen.Versus;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_screen!=Screen.Battle||_importedRound==null||!_importedRound.IsTraining||!_importedRound.StageReady||_backdrop.Visible)
                    throw new InvalidOperationException("Training scene missing.");
                void Tap(Key k){Input.ParseInputEvent(new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=true});Input.FlushBufferedEvents();Input.ParseInputEvent(new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=false});Input.FlushBufferedEvents();}
                Tap(Key.F3);
                int frame=_importedRound.Probe().Frame;
                for(int j=0;j<4;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound.Probe().Frame!=frame||!_importedRound.FramePaused)throw new InvalidOperationException("Training frame pause failed.");
                Tap(Key.F10);
                for(int j=0;j<4;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound.Probe().Frame!=frame+1||_importedRound.Probe().Blocked)throw new InvalidOperationException("Training single step failed.");
                Tap(Key.F3);
                for(int j=0;j<6;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound.Probe().Frame<=frame+1)throw new InvalidOperationException("Training resume failed.");
                void Hold(Key k,bool down){Input.ParseInputEvent(new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=down});Input.FlushBufferedEvents();}
                Key move=_bindings.Keys(0,FightAction.Right)[0];
                var movementStart=_importedRound.Probe();
                int initialClock=_importedRound.PracticeProbe().Clock;
                Hold(move,true);
                for(int j=0;j<18;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                Hold(move,false);
                if(_importedRound.Probe().Blocked||_importedRound.Probe().X<=movementStart.X||_importedRound.PracticeProbe().Clock!=initialClock)
                    throw new InvalidOperationException("Training real movement or unlimited time failed.");
                if(n==0)
                {
                    Hold(move,true);for(int j=0;j<22;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);Hold(move,false);
                    int paid=_importedRound.PaidContacts;
                    Key attack=_bindings.Keys(0,FightAction.LightPunch)[0];Hold(attack,true);
                    for(int j=0;j<48;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    Hold(attack,false);
                    if(_importedRound.Probe().Blocked||_importedRound.PaidContacts<=paid)throw new InvalidOperationException("Practice actual contact missing.");
                    Tap(Key.F12);int endIndex=_importedRound.PracticeProbe().ReviewIndex;Tap(Key.Pageup);
                    if(!_importedRound.PracticeProbe().ReviewVerified||_importedRound.PracticeProbe().ReviewIndex>=endIndex)
                        throw new InvalidOperationException("Review previous contact not reachable.");
                    Tap(Key.F12);
                    for(int j=0;j<620;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    if(_importedRound.PracticeProbe().ReviewCount!=600||_importedRound.Probe().Blocked)
                        throw new InvalidOperationException("600-frame practice history not retained.");
                }
                int live=_importedRound.Probe().Frame;
                Tap(Key.F12);
                var review=_importedRound.PracticeProbe();
                if(!review.ReviewVerified||review.DisplayFrame!=live||review.ReviewIndex!=review.ReviewCount-1)throw new InvalidOperationException("Practice review could not verify live end frame.");
                Tap(Key.Home);
                var first=_importedRound.PracticeProbe();
                if(!first.ReviewVerified||first.ReviewIndex!=0||first.DisplayFrame>=live)throw new InvalidOperationException("Practice review could not restore earliest frame.");
                for(int j=0;j<4;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound.Probe().Frame!=live)throw new InvalidOperationException("Review modified live simulation.");
                Tap(Key.Right);Tap(Key.End);Tap(Key.F12);
                if(_importedRound.PracticeProbe().ReviewIndex!=-1||_importedRound.Probe().Frame!=live)
                    throw new InvalidOperationException("Closing review changed the practice state.");
                Tap(Key.Escape);
                if(!_importedRound.IsPaused)throw new InvalidOperationException("Training pause menu failed.");
                Tap(Key.Down);Tap(Key.Enter); // Training settings
                if(!_importedRound.TrainingSettingsOpen)throw new InvalidOperationException("Training settings inaccessible.");
                Tap(Key.Right);
                if(_importedRound.DummyMode==0)throw new InvalidOperationException("Training dummy setting did not change.");
                Tap(Key.Down);Tap(Key.Right);
                bool full=_importedRound.CanUseFullPower;
                if(full)Tap(Key.Right);
                else if(HasArg("--ui-imported-fullpower-required"))throw new InvalidOperationException("Outdated compiled source power controller.");
                // Full power is selected only when both verified banks can execute the native write.
                Tap(Key.Escape);Tap(Key.Down);Tap(Key.Enter); // Reset position
                if(_importedRound.IsPaused||_importedRound.Probe().Frame>2||_importedRound.DummyMode==0||!_importedRound.PracticePowerPreset)
                    throw new InvalidOperationException("Training reset failed or lost configuration.");
                for(int j=0;j<120;j++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(_importedRound.PracticeProbe().StateType!="C"||_importedRound.Probe().Blocked)
                    throw new InvalidOperationException("Crouching dummy input did not reach the source state.");
                Tap(Key.Escape);for(int j=0;j<4;j++)Tap(Key.Down);Tap(Key.Enter);
                for(int j=0;j<3;j++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(_screen!=Screen.MainMenu||_importedRound!=null)throw new InvalidOperationException("Training return failed.");
                GD.Print($"IMPORTED PRACTICE PAIR PASS {n} fullPower={full}");
            }
            GD.Print($"IMPORTED PRACTICE PASS entries={_importedCatalog.Entries.Count}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("IMPORTED PRACTICE FAIL "+e);GetTree().Quit(7);}
    }

}

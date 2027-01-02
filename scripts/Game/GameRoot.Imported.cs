using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private ImportedRosterCatalog? _importedCatalog;
    private RoundLab? _importedRound;
    private readonly int[] _importedIndices=[0,1];
    private readonly bool[] _importedReady=[false,false];
    private string _importedError="";
    private void OpenImportedCatalog()
    {
        if(ResourcePolicy.DisablePacks)return;
        var path=ArgString("--ui-imported-data");
        if(path==null)
        {
            path=ProjectSettings.GlobalizePath("user://wingph-imports");
            // Distributions may carry the converted catalog beside the executable.
            // Explicit/user data takes priority; the editor never probes its install directory.
            if(!System.IO.File.Exists(Path.Combine(path,"imported-roster.json"))&&!OS.HasFeature("editor"))
                path=Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!,"wingph-imports");
        }
        if(!System.IO.File.Exists(Path.Combine(path,"imported-roster.json")))return;
        try{_importedCatalog=ImportedRosterCatalog.Open(path);GD.Print($"[ImportedRoster] entries={_importedCatalog.Entries.Count}");}
        catch(Exception e){GD.PushWarning("[ImportedRoster] "+e.Message);}
    }
    private void ShowImportedPicker()
    {
        if(ResourcePolicy.DisablePacks||_importedCatalog==null)return;
        _importedIndices[0]=0;_importedIndices[1]=Math.Min(1,_importedCatalog.Entries.Count-1);
        _importedReady[0]=_importedReady[1]=false;_importedError="";Go(Screen.ImportedSelect);
    }
    private void BuildImportedPicker()
    {
        if(_importedCatalog==null)return;
        AddLabel(_ui,L10n.T("menu.imported"),new(80,60),new(1120,62),40,_extra,Colors.White,HorizontalAlignment.Center);
        AddLabel(_ui,L10n.Chinese?"独立导入回合｜仅已验证外部角色｜选择后双方确认":"Imported round | verified external roster | confirm both seats",new(80,126),new(1120,32),20,_regular,GameUi.Muted,HorizontalAlignment.Center);
        for(int seat=0;seat<2;seat++)
        {
            int s=seat,x=seat==0?140:710;
            var entry=_importedCatalog.Entries[_importedIndices[seat]];
            AddLabel(_ui,$"P{seat+1}",new(x,200),new(430,52),36,_extra,GameUi.Gold,HorizontalAlignment.Center);
            AddLabel(_ui,L10n.Chinese?entry.DisplayNameZh:entry.DisplayName,new(x,275),new(430,58),32,_bold,Colors.White,HorizontalAlignment.Center);
            AddLabel(_ui,$"{_importedIndices[seat]+1}/{_importedCatalog.Entries.Count}",new(x,336),new(430,36),24,_regular,GameUi.Muted,HorizontalAlignment.Center);
            Button prev=new(){Text="◀",Position=new(x+70,390),Size=new(100,60),Disabled=_importedReady[seat]};
            Button next=new(){Text="▶",Position=new(x+260,390),Size=new(100,60),Disabled=_importedReady[seat]};
            Button ok=new(){Text=_importedReady[seat]?(L10n.Chinese?"已确认":"Ready"):(L10n.Chinese?"确认":"Confirm"),Position=new(x+135,480),Size=new(160,60),Disabled=_importedReady[seat]};
            prev.Pressed+=()=>MoveImported(s,-1);next.Pressed+=()=>MoveImported(s,1);ok.Pressed+=()=>ConfirmImported(s);
            _ui.AddChild(prev);_ui.AddChild(next);_ui.AddChild(ok);
        }
        Button back=new(){Text=L10n.Chinese?"返回":"Back",Position=new(560,610),Size=new(160,48)};back.Pressed+=ShowMainMenu;_ui.AddChild(back);
        if(_importedError.Length>0)AddLabel(_ui,_importedError,new(80,560),new(1120,42),17,_regular,Colors.OrangeRed,HorizontalAlignment.Center);
    }
    private void MoveImported(int seat,int step)
    {
        if(_importedCatalog==null||_importedReady[seat])return;
        int n=_importedCatalog.Entries.Count;_importedIndices[seat]=(_importedIndices[seat]+step+n)%n;_audio.Move();Rebuild();
    }
    private void ImportedSelectInput(MenuInput input)
    {
        int seat=Math.Clamp(input.Seat,0,1);
        switch(input.Command)
        {
            case MenuCommand.Left:case MenuCommand.Up:MoveImported(seat,-1);break;
            case MenuCommand.Right:case MenuCommand.Down:MoveImported(seat,1);break;
            case MenuCommand.Confirm:ConfirmImported(seat);break;
            case MenuCommand.Back:case MenuCommand.Pause:ShowMainMenu();break;
        }
    }
    private void ConfirmImported(int seat)
    {
        if(_importedCatalog==null)return;
        _importedReady[seat]=true;_audio.Confirm();
        if(!_importedReady.All(x=>x)){Rebuild();return;}
        try
        {
            var left=_importedCatalog.Load(_importedCatalog.Entries[_importedIndices[0]].Id);
            var right=_importedCatalog.Load(_importedCatalog.Entries[_importedIndices[1]].Id);
            _importedRound=new RoundLab{Scale=new(1280f/960f,720f/540f)};
            _importedRound.ConfigureImported(left,right,L10n.Chinese,LeaveImportedRound);
            _menu.ReleaseAll();Go(Screen.ImportedFight);AddChild(_importedRound);
        }
        catch(Exception e)
        {
            if(_importedRound!=null){_importedRound.QueueFree();_importedRound=null;}
            _importedReady[0]=_importedReady[1]=false;_importedError=e.Message;Go(Screen.ImportedSelect);
        }
    }
    private void LeaveImportedRound()
    {
        if(_importedRound==null)return;
        RemoveChild(_importedRound);_importedRound.QueueFree();_importedRound=null;
        _menu.ReleaseAll();ShowMainMenu();
    }
    // Opt-in headless diagnostic; normal startup never drives UI or exits.
    private async Task RunImportedSmoke()
    {
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            ShowMainMenu();
            int menu=MainMenuIndex("menu.imported");
            if(_importedCatalog==null)
            {
                if(menu>=0)throw new InvalidOperationException("No-pack menu changed.");
                GD.Print("IMPORTED SHELL NO-PACK PASS");GetTree().Quit();return;
            }
            if(menu<0)throw new InvalidOperationException("External roster has no menu entry.");
            for(int pair=0;pair<_importedCatalog.Entries.Count;pair++)
            {
                _mainIndex=menu;ConfirmMain();
                if(_screen!=Screen.ImportedSelect)throw new InvalidOperationException("Picker not opened.");
                for(int i=0;i<pair;i++){ImportedSelectInput(new(MenuCommand.Right,0));ImportedSelectInput(new(MenuCommand.Right,1));}
                ImportedSelectInput(new(MenuCommand.Confirm,0));
                ImportedSelectInput(new(MenuCommand.Confirm,1));
                if(_screen!=Screen.ImportedFight||_importedRound==null)throw new InvalidOperationException("Round not opened: "+_importedError);
                var initial=_importedRound.EmbeddedProbe();
                void KeyEvent(Key k,bool pressed)=>Input.ParseInputEvent(new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=pressed});
                KeyEvent(Key.D,true);
                for(int i=0;i<18;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                KeyEvent(Key.D,false);
                var advanced=_importedRound.EmbeddedProbe();
                if(advanced.Blocked||advanced.Frame<=initial.Frame||advanced.X<=initial.X)
                    throw new InvalidOperationException($"No live keyboard advancement {initial} -> {advanced}");
                KeyEvent(Key.Escape,true);Input.FlushBufferedEvents();KeyEvent(Key.Escape,false);Input.FlushBufferedEvents();
                for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(_screen!=Screen.MainMenu||_importedRound!=null)throw new InvalidOperationException("Return to main menu failed.");
                GD.Print($"IMPORTED SHELL PAIR PASS pair={pair} frame={advanced.Frame} move={advanced.X-initial.X:F2}");
            }
            GD.Print($"IMPORTED SHELL PASS entries={_importedCatalog.Entries.Count}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("IMPORTED SHELL FAIL "+e);GetTree().Quit(7);}
    }
}

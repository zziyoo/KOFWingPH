using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static class Continuous
{
    internal static readonly string[] Routes=["blockcounter","repeat","counter","trade","return","reverse","reblock","hitblock","simultaneous",
        "tradeback","fartrade","empty","whiffblock"];

    internal static InputBits Input(string route,int role,int t,InputBits fwd,InputBits back)
    {
        if(route is "repeat" or "counter")return LegacyPlan.Input(route,role,t,fwd,back);
        if(route=="blockcounter")return role==0 && t==553?InputBits.LightPunch:Input("return",role,t,fwd,back);
        const InputBits punch=InputBits.LightPunch;
        if(t<386)return role==1?0:t switch{184 or 197=>fwd,>184 and <197=>back,198=>punch,_=>0};
        bool near=route is "trade" or "tradeback" or "return" or "reblock" or "empty" or "simultaneous";
        if(t<386+(near?(role==0?44:59):(role==0?51:52)))return fwd;
        if(t==474)return route=="simultaneous" || (role==0)==(route is not("reverse" or "hitblock"))?punch:0;
        if(t is >=475 and <489 && (role==1 && route is "return" or "reblock" or "empty" ||
            role==0 && route=="reverse"))return back;
        if(t==476 && role==1 && route is "trade" or "tradeback" or "fartrade")return punch;
        return route switch
        {
            "trade"=>t>=505 && t<(role==0?510:518)?fwd:role==0 && t==560?punch:0,
            "tradeback"=>t>=510 && t<(role==0?518:520)?fwd:role==1 && t==560?punch:0,
            "return" or "reblock" when role==1=>t is >=498 and <506?fwd:t==551?punch:0,
            "reverse" when role==0=>t is >=504 and <515?fwd:t==557?punch:0,
            "empty"=>t==(role==1?530:550)?punch:0,
            "reblock" when role==0 && t is >=552 and <566=>back,
            "hitblock" when role==1=>t is >=510 and <520?fwd:t is >=563 and <577?back:0,
            "hitblock" when role==0 && t==562=>punch,
            "whiffblock" when role==1 && t==525=>punch,
            "whiffblock" when role==0=>t is >=526 and <540?back:t==561?punch:0,
            _=>0
        };
    }

    internal static void RejectEdges(string route,int seat,BattleState state,
        BattleSimulation sim,Action<Action> reject)
    {
        int tick=state.Frame;
        void Try(InputBits x,InputBits y)=>reject(()=>sim.Step(state,
            new(tick,seat==0?x:y,seat==0?y:x)));
        const InputBits punch=InputBits.LightPunch;
        var fwd=seat==0?InputBits.Right:InputBits.Left;
        var back=seat==0?InputBits.Left:InputBits.Right;
        if(route=="trade")
        {
            if(tick==445)Try(0,punch);           // no isolation on release
            if(tick==475)Try(0,punch);           // unsupported one-tick offset
            if(tick==479)Try(punch,0);           // payment tick
            if(tick==501)Try(0,back);            // only one receiver free
            if(tick==505)Try(fwd|punch,0);
            if(tick==518)Try(0,back);            // below measured geometry
        }
        if(route=="return")
        {
            if(tick==476)Try(0,0);               // early guard release
            if(tick==490)Try(0,fwd);             // re-guard after release
            if(tick==497)Try(0,back);            // still processing 140
            if(tick==498)Try(0,fwd);             // backward movement unlinked
            if(tick==507)Try(0,punch);           // insufficient neutral gap
        }
    }

    internal static void RejectHistory(string route,BattleState s,
        Action<Func<SourceActualNeutralFrame,SourceActualNeutralFrame>> reject)
    {
        if(route=="trade" && s.Frame==479)
        {
            reject(f=>f with{Hit=f.Hit! with{Paid=true}});
            reject(f=>f with{Hit=f.Hit! with{Boundary=f.Hit.Boundary with{AttackBox=999}}});
            reject(f=>f with{Hit=f.Hit! with{Origin=f.Hit.Origin! with{Mutual=false}}});
        }
        if(route=="trade" && s.Frame==501)
            reject(f=>f.State==0?f with{AirTime=2}:f);
        if(route=="return" && s.Frame==498)
        {
            reject(f=>f with{Exchanges=f.Exchanges! with{Guard=f.Exchanges.Guard! with{Released=false}}});
            reject(f=>f with{Exchanges=f.Exchanges! with{Guard=f.Exchanges.Guard! with{PaidFrame=-1}}});
            reject(f=>f with{Exchanges=f.Exchanges! with{Guard=f.Exchanges.Guard! with{OriginX=0}}});
            reject(f=>f with{Signals=f.Signals! with{Guarded=false}});
        }
        if(route=="trade" && s.Frame==525)
        {
            reject(f=>f with{Exchanges=f.Exchanges! with{ReceivedP1=null}});
            reject(f=>f with{Exchanges=f.Exchanges! with{ReceivedP2=f.Exchanges.ReceivedP2! with{Paid=false}}});
        }
        if(s.Frame==525 && route is "trade" or "return" or "reverse")
        {
            reject(f=>f with{Exchanges=null});
            reject(f=>f with{Exchanges=f.Exchanges! with{End=f.Exchanges.End-1}});
            reject(f=>f with{Exchanges=f.Exchanges! with{Earned=f.Exchanges.Earned+1}});
            reject(f=>f with{Exchanges=f.Exchanges! with{Previous=f.Exchanges}});
        }
    }
}

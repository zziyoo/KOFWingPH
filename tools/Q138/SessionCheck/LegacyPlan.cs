using NewKOF.BattleCore.Input;

static class LegacyPlan
{
    internal static readonly string[] Routes=new[]{"reverse","guard","lead","reply","repeat","whiff","counter","trade"};

    internal static InputBits Input(string route,int role,int t,InputBits fwd,InputBits back)
    {
        if(role==0 && t<386)return t switch{184 or 197=>fwd,>184 and <197=>back,198=>InputBits.LightPunch,_=>0};
        bool near=route is "lead" or "guard" or "trade";
        if(t>=386 && t<386+(near?(role==0?44:59):(role==0?51:52)))return fwd;
        if(t==474 && (role==0)==(near || route=="whiff"))return InputBits.LightPunch;
        if(route is "guard" or "reverse" && t is >=475 and <489 && (role==1)==near)return back;
        if(t==476 && (route=="counter" && role==0 || route=="trade" && role==1))return InputBits.LightPunch;
        if(role==1 && (route=="lead" && t is >=515 and <523 ||
            route is "reply" or "repeat" or "counter" && t>=510 && t<(route=="repeat"?518:520)))return fwd;
        if(role==1 && (t==565 && route=="lead" || t==525 && route=="whiff" || t==562 && route=="repeat") ||
           role==0 && t==562 && route is "reply" or "counter")return InputBits.LightPunch;
        return 0;
    }
}

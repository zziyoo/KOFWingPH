using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActionBank
{
    internal static int FrontEdgeBodyDistance(SourceLiveStageBounds bounds,float x,int facing,float frontWidth)
    {
        if(!bounds.Valid||!float.IsFinite(x)||!float.IsFinite(frontWidth)||facing is not (1 or -1))
            throw new InvalidOperationException("Unproved positive ground edge geometry.");
        return checked((int)((facing==1?bounds.XMax-x:x-bounds.XMin)-frontWidth));
    }

    private static bool Register(string key, out bool real, out int index)
    {
        real = key.StartsWith("fvar(", StringComparison.Ordinal);
        index = -1;
        bool system=key.StartsWith("sysvar(",StringComparison.Ordinal);
        int start = real ? 5 : system?7:4;
        return (real || system || key.StartsWith("var(", StringComparison.Ordinal)) && key.EndsWith(')') &&
            key.Length > start + 1 && (key[start] != '0' || key.Length == start + 2) &&
            int.TryParse(key.AsSpan(start, key.Length - start - 1), NumberStyles.None, CultureInfo.InvariantCulture, out index) &&
            index >= 0 && index < (real ? 40 : system?16:60);
    }

    private static bool GroundReactionState(int state)=>state is 290 or 291 or 292 or 293 or >=150 and <=153 or 5000 or 5001 or 5010 or 5011 or 5020 or 5030 or 5035 or 5040 or 5050 or 5070 or 5071 or 5100 or 5101 or 5110 or 5120 or 5200 or 5201 or 5210;
    private static bool ReactionSymbol(string key)=>key is "ghv.animtype" or "ghv.groundtype" or "ghv.airtype" or "ghv.damage" or "ghv.hitshaketime" or "ghv.hittime" or
        "ghv.slidetime" or "ghv.ctrltime" or "ghv.xvel" or "ghv.yvel" or "ghv.xaccel" or "ghv.yaccel" or "ghv.guarded" or "ghv.fall" or "ghv.fall.yvel" or "ghv.fall.recover";
    private static bool SymbolKnown(string key) => key is "name" or "authorname" or "id" or "time" or "animtime" or "anim" or "stateno" or
        "prevstateno" or "statetype" or "movetype" or "ctrl" or "facing" or "movecontact" or "movehit" or
        "moveguarded" or "movereversed" or "hitcount" or "uniqhitcount" or "guardcount" or
        "hitpausetime" or "pausetime" or "random" or "power" or "powermax" or "alive" or
        "life" or "lifemax" or "roundstate" or "p2movetype" or "p2statetype" or "p2stateno" or "p2life" or "p2name" or
        "palno" or "gametime" or "ishelper" or "teamside" or "numpartner" or "numenemy" or "teammode" or "drawgame" or "hitover" or "hitshakeover" or "hitfall" or "canrecover" or "mugenversionmajor" or "local.ateq0orsv0" or "inguarddist" or "win" or "winko" or "lose" or "matchover" or "numproj" or "frontedgebodydist" or "pos x" or "pos y" or "vel x" or "vel y" or "p2dist x" or
        "p2dist y" or "p2bodydist x" or "p2bodydist y" or "movement.stand.friction" or
        "movement.crouch.friction" or "movement.yaccel" or "movement.stand.friction.threshold" or
        "movement.crouch.friction.threshold" or "movement.air.gethit.groundlevel" or "movement.air.gethit.trip.groundlevel" or "movement.air.gethit.groundrecover.ground.threshold" or "movement.air.gethit.airrecover.threshold" or "movement.air.gethit.airrecover.yaccel" or "movement.air.gethit.groundrecover.groundlevel" or "movement.down.bounce.offset.x" or "movement.down.bounce.offset.y" or "movement.down.bounce.yaccel" or "movement.down.bounce.groundlevel" or "movement.down.friction.threshold" or "velocity.walk.fwd.x" or "velocity.walk.back.x" or
        "velocity.run.fwd.x" or "velocity.run.fwd.y" or "velocity.run.back.x" or "velocity.run.back.y" or
        "velocity.jump.neu.x" or "velocity.jump.y" or "velocity.jump.fwd.x" or "velocity.jump.back.x" or "velocity.runjump.fwd.x" or "velocity.runjump.back.x" or "velocity.runjump.y" or "velocity.air.gethit.groundrecover.x" or "velocity.air.gethit.groundrecover.y" or "velocity.air.gethit.airrecover.mul.x" or "velocity.air.gethit.airrecover.mul.y" or "velocity.air.gethit.airrecover.add.x" or "velocity.air.gethit.airrecover.add.y" or "velocity.air.gethit.airrecover.up" or "velocity.air.gethit.airrecover.down" or "velocity.air.gethit.airrecover.fwd" or "velocity.air.gethit.airrecover.back" ||
        key is "data.life" or "data.power" or "data.attack" or "data.defence" or "size.xscale" or "size.yscale" or "size.height" or "size.ground.front" or
            "size.ground.back" or "size.air.front" or "size.air.back" or "size.attack.dist" or
            "size.attack.dist.width.front" or "size.attack.dist.width.back" ||
        ReactionSymbol(key)||Register(key, out _, out _);

    private static SourceActionValue Numeric(string text)
    {
        if (text.Contains('.'))
        {
            float f = float.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            Need(Math.Abs(f) <= 100_000_000, "Source literal out of range.");
            return SourceActionValue.Number(f);
        }
        return new(int.Parse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
    }

    private static void ValidateExpression(JsonElement node, int depth = 0,
        Action<string>? guarded = null, bool conditionalLine = false)
    {
        Need(depth < 40, "Source expression nesting exceeded.");
        Shape(node, "kind", "value", "args");
        string kind = Text(node, "kind");
        string op = node.GetProperty("value").GetString() ?? throw new ArgumentException("Null operand.");
        var a = node.GetProperty("args");
        int n = a.GetArrayLength();
        Need(op.Length <= 1024 && kind switch
        {
            "number" => n == 0,
            "string" => n == 0,
            "command" => n == 0 && op.Length > 0,
            "subject-command" => n==1 && op is "root" or "parent" && Text(a[0],"kind")=="command",
            "unresolved" => n == 0 && op.Length > 0 && guarded != null && conditionalLine,
            "hitdefattr" => n == 0 && int.TryParse(op, NumberStyles.None, CultureInfo.InvariantCulture, out int mask) &&
                (mask & 7) != 0 && (mask & ~0x7fc7) == 0,
            "symbol" => n == 0 && SymbolKnown(op),
            "unary" => n == 1 && op is "+" or "-" or "!" or "~",
            "binary" => n == 2 && op is "+" or "-" or "*" or "/" or "%" or "=" or "!=" or "<" or ">" or
                "<=" or ">=" or "&" or "|" or "^" or "&&" or "||" or "^^",
            "group" => guarded != null && n == 2 && op is "&&" or "||",
            "assign" => n == 2 && op == ":=" && Text(a[0], "kind") == "symbol" && Register(Text(a[0], "value"), out _, out _),
            "parent-animelem" => n==1&&op=="="&&Text(a[0],"kind")=="number"&&Numeric(Text(a[0],"value")).AsInt is >=1 and <=9999999,
            "legacy-animelem" => n==2&&op is "=" or "!=" or "<" or ">" or "<=" or ">=",
            "interval" => n == 3 && op is "=[]" or "=[)" or "=(]" or "=()" or "!=[]" or "!=[)" or "!=(]" or "!=()",
            "subject" => n == 2 && op is "helper" or "enemy" or "enemynear" or "parent" or "root" or "target" &&
                Text(a[1], "kind") == "symbol" && (PeerField(Text(a[1], "value")) ||
                op is "root" or "parent" or "target" && Text(a[1],"value") is "palno" or "pos x" or "pos y" or "alive" or "lifemax" ||
                op is "enemy" or "enemynear" or "target" && Text(a[1],"value") is "vel x" or "vel y" or "pos y"),
            "call" => n == 1 && op is "animelemtime" or "animelemtime-direct" or "animelemno" or "animexist" or "selfanimexist" or "abs" or "ceil" or "floor" or "sin"
                    or "numhelper" or "numexplod" or "numtarget" or "numprojid" or "ishelper" ||
                n == 2 && op is "min" or "max" ||
                n == 2 && op=="native-float-power" && Text(a[0],"kind")=="number" &&
                    Numeric(Text(a[0],"value")).Real is float positive && positive>0 ||
                n == 3 && op is "ifelse" or "cond",
            _ => false
        }, "Unknown or malformed source operand " + kind);
        if (kind == "number") _ = Numeric(op);
        if (kind == "unresolved") guarded!(op);
        for (int i = 0; i < n; i++)
            ValidateExpression(a[i], depth + 1, kind == "group" ? guarded : null, kind == "group" && i == 1);
    }

    private static bool PeerField(string key) => key is "time" or "ctrl" or "facing" or "life" or "power" or "id" or "hitover" or "win" or "lose" or "drawgame" or "teamside" or "teammode" or
        "stateno" or "statetype" or "movetype" or "anim" || Register(key, out _, out _);

    private static readonly string[] HitFields = ("""
        attr guardflag hitflag ground.type air.type animtype air.animtype fall.animtype id chainid nochainid kill guard.kill
        fall.kill keepstate hitonce air.juggle getpower getpower.2 damage guarddamage givepower givepower.2
        numhits hitsound.bank hitsound.group hitsound.number guardsound.bank guardsound.group guardsound.number
        priority priority.type p1stateno p2stateno p2getp1state sprpriority p2sprpriority forcestand forcecrouch forcenofall fall.damage fall.xvelocity
        fall.yvelocity fall.recover fall.recovertime sparkno.bank sparkno guard.sparkno.bank guard.sparkno sparkxy
        sparkxy.2 down.hittime p1facing p1getp2facing mindist mindist.2 maxdist maxdist.2 snap snap.2 p2facing
        air.hittime fall air.fall air.cornerpush.velmul air.cornerpush.veloff down.bounce down.velocity down.velocity.2
        down.cornerpush.velmul down.cornerpush.veloff ground.hittime guard.hittime guard.dist guard.dist.2
        guard.dist.width guard.dist.width.2 guard.dist.height guard.dist.height.2 hitpauseattacker
        hitpausedefender guardpauseattacker guardpausedefender air.velocity air.velocity.2 airguard.velocity
        airguard.velocity.2 ground.slidetime guard.slidetime guard.ctrltime airguard.ctrltime ground.velocity
        ground.velocity.2 guard.velocity guard.velocity.2 ground.cornerpush.velmul ground.cornerpush.veloff
        guard.cornerpush.velmul guard.cornerpush.veloff airguard.cornerpush.velmul airguard.cornerpush.veloff
        xaccel yaccel palfx.time palfx.add palfx.add.2 palfx.add.3 palfx.mul palfx.mul.2 palfx.mul.3
        palfx.sinadd palfx.sinadd.2 palfx.sinadd.3 palfx.sinadd.4 palfx.invertall palfx.color envshake.time
        envshake.ampl envshake.freq envshake.phase fall.envshake.time fall.envshake.ampl fall.envshake.freq
        fall.envshake.phase dizzypoints guardpoints
        """).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    internal static void ValidateAfterImageLiteralFields(Dictionary<string,JsonElement> values)
    {
        // Negative banks sort JSON object keys. All palette operands are literal,
        // so order is restored here before the shared shape/range validator.
        string[] colors=["palbright","palcontrast","palpostbright","paladd","palmul"];
        string[] order=["time","length","timegap","framegap","palcolor","palinvertall",..colors.SelectMany(k=>new[]{k,k+".2",k+".3"}),"trans","sprpriority","ignorehitpause"];
        Need(values.Keys.All(order.Contains),"Unexpected AfterImage operand.");
        ValidateFields("afterimage",order.Where(values.ContainsKey).ToDictionary(k=>k,k=>values[k],StringComparer.Ordinal));
    }

    private static void ValidateFields(string kind, Dictionary<string, JsonElement> values)
    {
        bool Has(string name) => values.ContainsKey(name);
        // The importer emits the native compiler order. Reordering an object
        // containing Random or assignment operands would change execution.
        bool Ordered(params string[] names) => values.Keys.SequenceEqual(names.Where(Has), StringComparer.Ordinal);
        bool Flag(string name, string pattern) => values.TryGetValue(name, out var item) && Text(item, "kind") == "string" &&
            Regex.IsMatch(item.GetProperty("value").GetString()!, @"\A(?:" + pattern + @")\z",
                RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        bool Pure(JsonElement e)=>Text(e,"kind")!="assign"&&(Text(e,"kind")!="symbol"||Text(e,"value")!="random")&&e.GetProperty("args").EnumerateArray().All(Pure);
        bool SignedLiteral(string name,int lo,int hi)
        {
            if(!values.TryGetValue(name,out var e))return false;
            int sign=1;
            if(Text(e,"kind")=="unary"&&Text(e,"value")=="-")
            {
                var children=e.GetProperty("args");if(children.GetArrayLength()!=1)return false;
                sign=-1;e=children[0];
            }
            return Text(e,"kind")=="number"&&int.TryParse(Text(e,"value"),out int n)&&(long)sign*n>=lo&&(long)sign*n<=hi;
        }
        bool Sound(string name) => Flag(name + ".bank", "[SF]") && Has(name + ".group") && Has(name + ".number");
        bool OptionalSound(string name) => !Has(name + ".bank") && !Has(name + ".group") && !Has(name + ".number") || Sound(name);
        bool Axis(string name, string allowed) => values.TryGetValue(name, out var value) &&
            Text(value, "kind") == "string" && Text(value, "value") is { Length: 1 } flag && allowed.Contains(flag[0]);
        if(kind=="afterimage")
        {
            string[] colors=["palbright","palcontrast","palpostbright","paladd","palmul"];
            string[] order=["time","length","timegap","framegap","palcolor","palinvertall",..colors.SelectMany(k=>new[]{k,k+".2",k+".3"}),"trans","sprpriority","ignorehitpause"];
            bool OptionalInt(string name,int low,int high)=>!Has(name)||SignedLiteral(name,low,high);
            bool Palette(string k)
            {
                var keys=new[]{k,k+".2",k+".3"};
                return keys.All(x=>!Has(x))||keys.All(x=>Has(x)&&(k=="palmul"?
                    Text(values[x],"kind")=="number"&&float.TryParse(Text(values[x],"value"),NumberStyles.Float,CultureInfo.InvariantCulture,out float v)&&v is >=0 and <=8:
                    SignedLiteral(x,-4096,4096)));
            }
            Need(Ordered(order)&&SignedLiteral("time",-1,600)&&OptionalInt("length",1,60)&&OptionalInt("timegap",1,60)&&OptionalInt("framegap",1,60)&&
                OptionalInt("palcolor",0,256)&&OptionalInt("palinvertall",0,1)&&OptionalInt("sprpriority",-16,16)&&OptionalInt("ignorehitpause",0,1)&&
                colors.All(Palette)&&(!Has("trans")||Flag("trans","NONE|ADD|ADD1|SUB")),"Invalid bounded AfterImage operands.");
            return;
        }
        if(kind=="reversaldef")
        {
            string[] fields=["reversal.attr",..HitFields];
            string[] supported=["reversal.attr","attr","numhits","p1stateno","hitpauseattacker","hitpausedefender","sparkno.bank","sparkno","sparkxy","sparkxy.2","hitsound.bank","hitsound.group","hitsound.number"];
            Need(Ordered(fields)&&values.Keys.All(supported.Contains)&&Flag("reversal.attr","[SCA]+(?:,[NSHA][ATP])+")
                &&Has("numhits")&&Text(values["numhits"],"kind")=="number"&&
                (Has("p1stateno")?Flag("attr","[SC],SA")&&Text(values["numhits"],"value") is "0" or "1"&&
                    Text(values["p1stateno"],"kind")=="number"&&int.TryParse(Text(values["p1stateno"],"value"),out int destination)&&destination>=0:
                    Flag("attr","")&&Text(values["numhits"],"value")=="0"),
                "Invalid bounded reversal operands.");
            ValidateFields("hitdef",values.Where(x=>HitFields.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal));
            return;
        }
        if(kind=="projectile")
        {
            string[] projectileFields=["projid","projanim","projhitanim","projremanim","projcancelanim","projremove",
                "projremovetime","projpriority","projhits","projedgebound","projstagebound","projsprpriority",
                "ownpal","postype","velocity","velocity.2","offset","offset.2"];
            string[] nativePauseFields=["postype","projid","projremove","projremovetime","projhits","projpriority",
                "projhitanim","projremanim","projcancelanim","velocity","velocity.2",..HitFields,"offset","offset.2",
                "projsprpriority","projstagebound","projedgebound","projanim","pausemovetime","ownpal"];
            Need(Has("projanim")&&Has("velocity")&&(Has("pausemovetime")?Ordered(nativePauseFields):Ordered([..projectileFields,..HitFields]))&&
                (!Has("postype")||Flag("postype","P1"))&&(!Has("velocity.2")||Has("velocity"))&&(!Has("offset.2")||Has("offset")),
                "Invalid projectile operands.");
            ValidateFields("hitdef",values.Where(x=>HitFields.Contains(x.Key)).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal));
            return;
        }
        bool ok = kind switch
        {
            "statedef" => Ordered("type", "movetype", "physics", "hitcountpersist", "movehitpersist", "hitdefpersist",
                "sprpriority", "facep2", "juggle", "x", "y", "anim", "ctrl", "poweradd") &&
                Axis("type", "SCAUL") && Axis("movetype", "IAHU") && Axis("physics", "SCANU") && (!Has("y") || Has("x")),
            "statetypeset" => Ordered("statetype", "movetype", "physics") && values.Count > 0 &&
                (!Has("statetype") || Axis("statetype", "SCA")) && (!Has("movetype") || Axis("movetype", "IA")) &&
                (!Has("physics") || Axis("physics", "SCAN")),
            "hitvelset" => values.Count>0&&Ordered("x","y"),
            "gamemakeanim" => values.Count==4&&Ordered("x","y","under","value")&&Has("x")&&Has("y")&&Has("under")&&Has("value"),
            "fallenvshake" or "hitfalldamage" or "hitfallvel" => values.Count==0,
            "hitfallset" or "groundimpactfx" or "recoveryimpactfx" or "localset" or "playerpush"=>Ordered("value")&&Has("value"),
            "palfx"=>Has("time")&&Ordered("time","color","add","add.2","add.3","mul","mul.2","mul.3","sinadd","sinadd.2","sinadd.3","sinadd.4")&&
                (Has("color")?(values.Count==8&&new[]{"time","color","add","add.2","add.3","mul","mul.2","mul.3"}.All(Has)||
                    values.Count==5&&new[]{"time","color","add","add.2","add.3"}.All(Has)&&new[]{"add","add.2","add.3"}.All(k=>SignedLiteral(k,-255,255)))&&
                    Text(values["time"],"kind")=="number"&&Text(values["time"],"value")=="1"&&Text(values["color"],"kind")=="number"&&Text(values["color"],"value")=="1":
                    !Has("mul")||values.Count==7&&new[]{"time","add","add.2","add.3","mul","mul.2","mul.3"}.All(Has)),
            "forcefeedback" => Ordered("waveform","time","freq","freq.2","freq.3","freq.4","ampl","ampl.2","ampl.3","ampl.4","self")&&
                (!Has("waveform")||Flag("waveform","SINE|SQUARE|SINESQUARE|OFF")),
            "defencemulset" => Ordered("value")&&Has("value")&&Text(values["value"],"kind")=="number"&&Text(values["value"],"value")=="1",
            "veladd" or "velset" or "velmul" or "posadd" or "posset" => values.Count > 0 && Ordered("x", "y"),
            "varset" or "varadd" => values.Count == 1 && Register(values.Keys.Single(), out _, out _),
            "parentvarset" or "parentvaradd" => values.Count==1 && !values.Keys.Single().StartsWith("sysvar(",StringComparison.Ordinal) && Register(values.Keys.Single(),out _,out _),
            "varrandom" => Has("v") && Ordered("v", "range", "range.2"),
            "varrangeset" => Has("value") != Has("fvalue") && Ordered("first", "last", "value", "fvalue"),
            "changestate" or "selfstate" => Has("value") && Ordered("value", "ctrl", "anim"),
            "changeanim" or "changeanim2" => Has("value") && Ordered("elem", "elemtime", "value"),
            "envcolor" => values.Count==5&&new[]{"time","value","value.2","value.3","under"}.All(Has)&&Ordered("time","value","value.2","value.3","under"),
            "envshake" => Has("time")&&Ordered("time","ampl","phase","freq"),
            "ctrlset" or "poweradd" or "powerset" or "sprpriority" or "posfreeze" => Has("value") && Ordered("value"),
            "attackdist" => (Has("value") || Has("width")) && Ordered("value", "value.2", "width", "width.2"),
            "playsnd" => Sound("value") &&
                Ordered("value.bank", "value.group", "value.number", "channel", "lowpriority", "pan",
                    "abspan", "volume", "volumescale", "freqmul", "loop", "priority"),
            "stopsnd" => values.Count==1&&Has("channel")&&Text(values["channel"],"kind")=="number"&&
                Numeric(Text(values["channel"],"value")).AsInt is >=0 and <=255&&
                Numeric(Text(values["channel"],"value")).AsFloat==Numeric(Text(values["channel"],"value")).AsInt,
            "hitdef" => Flag("attr", "(?:[SCA]+,[NSH][ATP])?") && Ordered(HitFields) &&
                OptionalSound("hitsound") && OptionalSound("guardsound") &&
                (!Has("nochainid")||Flag("attr","[SA],SA")&&Has("id")&&Text(values["id"],"kind")=="number"&&Text(values["nochainid"],"kind")=="number"&&
                    Text(values["id"],"value")==Text(values["nochainid"],"value")&&Numeric(Text(values["nochainid"],"value")).AsInt>=0)&&
                Has("priority") == Has("priority.type") && (!Has("priority") || Flag("priority.type", "HIT|MISS|DODGE")) &&
                (!Has("guarddamage") || Has("damage")) && (!Has("hitpausedefender") || Has("hitpauseattacker")) &&
                (!Has("guardpausedefender") || Has("guardpauseattacker")) &&
                new[] { "sparkno", "guard.sparkno" }.All(k => Has(k) == Has(k + ".bank") && (!Has(k) || Flag(k + ".bank", "[SF]"))) &&
                new[] { "hitflag", "guardflag" }.All(k => !Has(k) || Flag(k, "[HAMLFDP]*[+-]?")) &&
                new[] { "ground.type", "air.type" }.All(k => !Has(k) || Flag(k, "HIGH|LOW|TRIP|NONE")) &&
                new[] { "animtype", "air.animtype", "fall.animtype" }.All(k => !Has(k) ||
                    Flag(k, "LIGHT|MEDIUM|HARD|HEAVY|BACK|UP|DIAGUP")),
            "width" => (Has("player") || Has("edge")) != Has("value") &&
                Ordered("edge", "edge.2", "player", "player.2", "value", "value.2"),
            "superpause" => values.Count is 8 or 9 or 10&&Ordered("time","movetime","pausebg","endcmdbuftime","darken","anim","p2defmul","poweradd","unhittable","sound")&&
                new[]{"time","movetime","pausebg","endcmdbuftime","darken","anim","poweradd","unhittable"}.All(Has)&&
                new[]{"time","movetime","pausebg","endcmdbuftime","darken","unhittable"}.All(k=>Text(values[k],"kind")=="number")&&
                Numeric(Text(values["time"],"value")).AsInt is >=1 and <=600&&(!Has("sound")&&Text(values["time"],"value")==Text(values["movetime"],"value")||
                    Has("sound")&&values.Count==10&&Text(values["sound"],"kind")=="unary"&&Text(values["sound"],"value")=="-"&&
                    values["sound"].GetProperty("args").GetArrayLength()==1&&Text(values["sound"].GetProperty("args")[0],"kind")=="number"&&
                    Text(values["sound"].GetProperty("args")[0],"value")=="1"&&Text(values["time"],"value")=="1"&&Text(values["movetime"],"value")=="0"&&
                    Text(values["darken"],"value")=="0"&&Text(values["p2defmul"],"value")=="1"&&Text(values["poweradd"],"value")=="0")&&
                Text(values["pausebg"],"value")=="1"&&Text(values["endcmdbuftime"],"value")=="0"&&
                Text(values["darken"],"value") is "0" or "1"&&Text(values["unhittable"],"value")=="1"&&
                Text(values["anim"],"kind")=="unary"&&Text(values["anim"],"value")=="-"&&
                values["anim"].GetProperty("args").GetArrayLength()==1&&Text(values["anim"].GetProperty("args")[0],"kind")=="number"&&
                Text(values["anim"].GetProperty("args")[0],"value")=="1"&&
                (!Has("p2defmul")||Text(values["p2defmul"],"kind")=="number"&&Numeric(Text(values["p2defmul"],"value")).AsFloat is >0 and <=10),
            "pause" => values.Count==4&&Ordered("time","movetime","pausebg","endcmdbuftime")&&
                new[]{"movetime","pausebg","endcmdbuftime"}.All(k=>Has(k)&&Text(values[k],"kind")=="number"&&Text(values[k],"value")== (k=="pausebg"?"1":"0")),
            "afterimagetime" => Ordered("time") && Has("time") && Text(values["time"], "kind")=="number" && Text(values["time"], "value")=="0",
            "makedust" => Ordered("spacing", "pos", "pos.2", "pos2", "pos2.2"),
            "hitoverride" => values.Count==4&&Ordered("attr","slot","stateno","time")&&Flag("attr","SCA,AP|SCA,NT,ST,HT,NA,SA,HA,NP,SP,HP")&&
                new[]{"slot","stateno","time"}.All(k=>Text(values[k],"kind")=="number")&&Text(values["slot"],"value")=="0"&&
                Numeric(Text(values["stateno"],"value")).AsInt is >=0 and <=9999999&&(Flag("attr","SCA,AP")?Numeric(Text(values["time"],"value")).AsInt is >=1 and <=3600:Numeric(Text(values["time"],"value")).AsInt==-1),
            "hitby" or "nothitby" => Has("value") != Has("value2") && Ordered("value", "value2", "time") &&
                Flag(Has("value") ? "value" : "value2", "[SCA]*(?:,(?:[NSHA][ATP]|[NSHA]))*"),
            "explod" or "fightfxexplod" => Ordered("postype","x","y","random.x","random.y","scalex","scaley","anim","id","bindtime","removetime","ownpal","ontop","pausemovetime","supermovetime","sprpriority","facing","ignorehitpause","shadow","removeongethit")&&
                (values.Count==16||kind=="explod"&&values.Count==16+(Has("shadow")?1:0)+(Has("removeongethit")?1:0)+(Has("random.x")?2:0)&&
                 Has("random.x")==Has("random.y")&&(!Has("random.x")||Flag("postype","P2")&&
                 new[]{"random.x","random.y"}.All(k=>Text(values[k],"kind")=="number"&&Numeric(Text(values[k],"value")).AsInt is >=0 and <=4096))&&
                 (!Has("shadow")||Text(values["shadow"],"kind")=="number"&&Text(values["shadow"],"value")=="0")&&
                 (!Has("removeongethit")||Text(values["removeongethit"],"kind")=="number"&&Text(values["removeongethit"],"value") is "0" or "1"))&&Flag("postype","P1|P2|LEFT|RIGHT|BACK")&&values.Values.All(Pure)&&
                (kind=="explod"||Flag("postype","P1")&&Text(values["anim"],"kind")=="number"&&
                    new[]{"bindtime","facing","ignorehitpause"}.All(k=>Text(values[k],"value")=="1")&&
                    new[]{"pausemovetime","ontop"}.All(k=>Text(values[k],"value")=="0")&&SignedLiteral("supermovetime",-1,0)&&
                    Text(values["id"],"kind")=="unary"&&Text(values["id"],"value")=="-"&&Text(values["id"].GetProperty("args")[0],"value")=="1"&&
                    Text(values["removetime"],"kind")=="unary"&&Text(values["removetime"],"value")=="-"&&Text(values["removetime"].GetProperty("args")[0],"value")=="2"),
            "helper" => (values.Count==11||values.Count==13&&new[]{"size.xscale","size.yscale"}.All(k=>Has(k)&&Text(values[k],"kind")=="number"&&Text(values[k],"value")=="1"))&&Ordered("name","postype","ownpal","size.xscale","size.yscale","stateno","keyctrl","id","x","y","facing","pausemovetime","supermovetime")&&
                Flag("name",@".{0,128}")&&Flag("postype","P1|LEFT|RIGHT")&&Text(values["keyctrl"],"kind")=="number"&&Text(values["keyctrl"],"value") is "0" or "1",
            "removeexplod" => values.Count==1&&Has("id"),
            "modifyexplod" => Has("id")&&Has("scalex")&&Has("scaley")&&Ordered("id","scalex","scaley","ignorehitpause")&&values.Values.All(Pure),
            "targetlifeadd" => values.Count==5&&Ordered("value","absolute","kill","dizzy","redlife")&&Text(values["absolute"],"value")=="0"&&Text(values["kill"],"value") is "0" or "1"&&new[]{"dizzy","redlife"}.All(k=>Text(values[k],"value")=="1"),
            "targetstate" => Has("value")&&Text(values["value"],"kind")=="number"&&
                (values.Count==1||values.Count==2&&Has("id")&&Ordered("id","value")&&Text(values["id"],"kind")=="number"&&Numeric(Text(values["id"],"value")).AsInt>=0),
            "hitadd" => values.Count==1&&Has("value")&&Text(values["value"],"kind")=="number"&&Text(values["value"],"value")=="1",
            "bindtotarget" => values.Count==3&&Ordered("time","x","y")&&Text(values["time"],"value")=="1",
            "targetbind" => values.Count==3&&Ordered("time","x","y")&&Text(values["time"],"kind")=="number"&&Text(values["time"],"value") is "1" or "-1",
            "screenbound" => values.Count==2&&Ordered("movecamera","movecamera.2")&&Text(values["movecamera"],"value") is "0" or "1"&&Text(values["movecamera.2"],"value")=="0",
            "bindtoroot" or "bindtoparent" => Has("x")&&Has("y")&&Ordered("time","facing","x","y"),
            "destroyself" => Ordered("removeexplods"),
            "assertspecial" => Has("flag") && Ordered("flag", "flag2", "flag3") && values.Values.All(a =>
                Text(a, "kind") == "string" && Text(a, "value") is "NOAUTOTURN" or "NOFACEP2" or "NOSHADOW" or "INVISIBLE" or "NOWALK" or "NOBARDISPLAY" or "UNGUARDABLE" or "NOFG" or "NOBG" or "GLOBALNOSHADOW"),
            "turn" or "null" or "movehitreset" or "gravity" => values.Count == 0,
            _ => false
        };
        Need(ok && values.Keys.All(key => key.Length <= 2 || key[^2] != '.' || key[^1] is < '2' or > '4' ||
            Has(key[^1] == '2' ? key[..^2] : key[..^1] + (char)(key[^1] - 1))), "Invalid operands for " + kind);
    }


    private sealed partial class Transaction
    {
        private SourceActionOpponent Opponent => _facts.Opponent ?? throw Missing("opponent");
        private static InvalidOperationException Missing(string key) => new("Missing live source read " + key);
        private IReadOnlyList<SourceActionSubject> Helpers => _facts.RootHelperSpawner?.Subjects(_facts.RootHelperSeat)??_facts.Subjects?.Helpers ?? throw Missing("helpers");
        private IReadOnlyList<int> Projectiles => _facts.Subjects?.ProjectileIds ?? throw Missing("projectiles");

        private SourceActionSubject? Target(int selector)
        {
            var targets=_facts.Subjects?.Targets??throw Missing("target inventory");
            var ids=_facts.Subjects?.TargetHitIds??throw Missing("target IDs");
            if(targets.Count!=ids.Count||targets.Any(t=>t==null||t.Actor==null||t.Actor.NativeId is null or <0||t.Actor.NativeId==_facts.NativeActorId)||
                !targets.Select(t=>t.HitId).SequenceEqual(ids)||targets.Select(t=>t.Actor.NativeId).Distinct().Count()!=targets.Count)
                throw Missing("target ownership");
            return targets.FirstOrDefault(t=>selector<0||t.HitId==selector)?.Actor;
        }

        private SourceActionValue Peer(string subject, int selector, string member)
        {
            SourceActionSubject? actor = subject switch
            {
                "helper" => Helpers.FirstOrDefault(h => selector <= 0 || h.Id == selector),
                "enemy" => _facts.Subjects?.Enemies?.ElementAtOrDefault(selector),
                "enemynear" => _facts.Subjects?.NearestEnemies?.ElementAtOrDefault(selector),
                "target" => Target(selector),
                "parent" when selector==0 => _facts.HelperContext?.Parent(),
                "root" when selector==0 => _facts.HelperContext?.Root(),
                _ => null
            };
            InvalidOperationException Unknown() => Missing($"{subject}({selector}),{member}");
            if (actor == null) throw Unknown();
            if(subject=="helper"&&_facts.HelperContext!=null&&actor.NativeId is int native&&native==_facts.NativeActorId)
                return Symbol(member);
            if (Register(member, out bool real, out int i))
            {
                if (real)
                    return actor.Floats != null && actor.Floats.TryGetValue(i, out float f)
                        ? SourceActionValue.Number(f) : throw Unknown();
                return actor.Variables != null && actor.Variables.TryGetValue(i, out int v)
                    ? new(v) : throw Unknown();
            }
            return member switch
            {
                "ctrl" => SourceActionValue.Flag(actor.Control ?? throw Unknown()),
                "facing" when actor.Facing is -1 or 1 => new(actor.Facing.Value),
                "time" when actor.Time >= 0 => new(actor.Time.Value),
                "life" => new(actor.Life ?? throw Unknown()),
                "power" => new(actor.Power ?? throw Unknown()),
                "palno" => new(actor.Palette??throw Unknown()),
                "alive" => SourceActionValue.Flag(actor.Alive??throw Unknown()),
                "lifemax" => new(actor.LifeMax??throw Unknown()),
                "pos x" => SourceActionValue.Number(actor.PositionX??throw Unknown()),
                "pos y" => SourceActionValue.Number(actor.PositionY??throw Unknown()),
                "vel x" when actor.VelocityX is float vx&&float.IsFinite(vx) => SourceActionValue.Number(vx),
                "vel y" when actor.VelocityY is float vy&&float.IsFinite(vy) => SourceActionValue.Number(vy),
                "hitover" => SourceActionValue.Flag(actor.HitOver??throw Unknown()),
                "win" => SourceActionValue.Flag(actor.Win??throw Unknown()),
                "lose" => SourceActionValue.Flag(actor.Lose??throw Unknown()),
                "drawgame" => SourceActionValue.Flag(actor.DrawGame??throw Unknown()),
                "teamside" => new(actor.TeamSide is >=0 and <=2?actor.TeamSide.Value:throw Unknown()),
                "teammode" => SourceActionValue.Literal(actor.TeamMode is {} mode&&Enum.IsDefined(mode)?mode.ToString().ToLowerInvariant():throw Unknown()),
                "id" => new(actor.NativeId ?? throw Unknown()),
                "stateno" => new(actor.State ?? throw Unknown()),
                "anim" => new(actor.Animation ?? throw Unknown()),
                "statetype" when actor.StateType is "S" or "C" or "A" or "L" => SourceActionValue.Literal(actor.StateType),
                "movetype" when actor.MoveType is "I" or "A" or "H" => SourceActionValue.Literal(actor.MoveType),
                _ => throw Unknown()
            };
        }

        private SourceActionValue Count(string kind, int id)
        {
            if (kind == "numhelper") return new(_facts.RootHelperSpawner?.Count(_facts.RootHelperSeat,id)??Helpers.Count(h => id <= 0 || h.Id == id));
            if (kind == "numprojid") return new(Projectiles.Count(p => p == Math.Max(0, id)));
            if(kind=="numexplod"&&_facts.ExplodContext is {} transaction)return new(transaction.Count(id));
            var ids = (kind == "numtarget" ? _facts.Subjects?.TargetHitIds : _facts.Subjects?.ExplodIds)
                ?? throw Missing(kind);
            return new(ids.Count(i => id < 0 || i == id));
        }
        private float Distance(bool horizontal, bool body = false)
        {
            var other = Opponent;
            float d = horizontal ? other.X - _x : other.Y - _y;
            if (horizontal)
            {
                if (Math.Abs(d) < .0001f) d = 0;
                if (body)
                {
                    float ownWidth = _bank.PlayerBox(_stateType, _width, _facts.Sizes, _facts.Front).Right;
                    float otherWidth = (d * _facing >= 0) == (other.Facing != _facing)
                        ? other.Front ?? throw Missing("opponent front") : -(other.Back ?? throw Missing("opponent back"));
                    d = d - ownWidth * _facing + otherWidth * other.Facing;
                }
                d *= _facing;
            }
            return _bank._truncateDistance ? checked((int)d) : d;
        }

        private SourceActionValue Symbol(string op)
        {
            if (Register(op, out bool real, out int index))
            {
                if (real)
                    return _floats.TryGetValue(index, out float f) ? SourceActionValue.Number(f) : throw Missing(op);
                return _variables.TryGetValue(op, out int i) ? new(i) : op.StartsWith("sysvar(",StringComparison.Ordinal)?new(0):throw Missing(op);
            }
            if (op.StartsWith("movement.", StringComparison.Ordinal)) return SourceActionValue.Number(_bank._movement[op[9..]]);
            if (op.StartsWith("velocity.", StringComparison.Ordinal)) return SourceActionValue.Number(_bank._movement[op]);
            return op switch
            {
                "name" => SourceActionValue.Literal(_facts.RootLabels?.Name??throw Missing(op)),
                "authorname" => SourceActionValue.Literal(_facts.RootLabels?.AuthorName??throw Missing(op)),
                "time" => new(_time), "animtime" => new(Air.Pose(_airTime, _airElement).AnimTime),
                "anim" => new(_animation), "stateno" => new(_state), "prevstateno" => new(_previous),
                "statetype" => SourceActionValue.Literal(_stateType), "movetype" => SourceActionValue.Literal(_moveType),
                "ctrl" => SourceActionValue.Flag(_ctrl), "facing" => new(_facing),
                "frontedgebodydist" => new(_facts.PositiveStageBounds is {} stage&&_stateType is "S" or "C"&&
                    !_borrowedState&&_facts.HelperContext==null?FrontEdgeBodyDistance(stage,_x,_facing,_width.EdgeFront):throw Missing(op)),
                "movecontact" => new(Math.Max(_contact.Hit, _contact.Guarded)),
                "movehit" => new(_contact.Hit), "moveguarded" => new(_contact.Guarded),
                "hitcount" => new(_counts?.Hits ?? throw Missing(op)),
                "uniqhitcount" => new(_counts?.UniqueHits ?? throw Missing(op)),
                "guardcount" => new(_counts?.Guards ?? throw Missing(op)),
                "movereversed" => new(_contact.Reversed), "hitpausetime" => new(_facts.HitPause),
                "pausetime" => new(_facts.ScriptedPauseTime??throw Missing(op)),
                "random" => new((_random ?? throw Missing("shared RNG")).Next()),
                "numproj" => new(Projectiles.Count),
                "power" => new(_facts.HelperContext?.Power()??_power), "powermax" => new(_powerMax),
                "data.life" => new(_bank.Profile.Life), "data.power" => new(_bank.Profile.PowerMax),
                "data.attack" => new(_bank.Profile.DataAttack??throw Missing(op)),
                "data.defence" => new(_bank.Profile.DataDefence??throw Missing(op)),
                "size.xscale" => SourceActionValue.Number(_bank.Profile.ScaleX),
                "size.yscale" => SourceActionValue.Number(_bank.Profile.ScaleY),
                "size.height" => SourceActionValue.Number(_bank.Profile.Height),
                "size.ground.front" => SourceActionValue.Number(_bank.Profile.Sizes.Standing.Front),
                "size.ground.back" => SourceActionValue.Number(_bank.Profile.Sizes.Standing.Back),
                "size.air.front" => SourceActionValue.Number(_bank.Profile.Sizes.Airborne.Front),
                "size.air.back" => SourceActionValue.Number(_bank.Profile.Sizes.Airborne.Back),
                "size.attack.dist" or "size.attack.dist.width.front" => SourceActionValue.Number(_bank.Profile.AttackDistance.Front),
                "size.attack.dist.width.back" => SourceActionValue.Number(_bank.Profile.AttackDistance.Back),
                "life" => new(_facts.Life ?? throw Missing(op)), "lifemax" => new(_facts.LifeMax ?? throw Missing(op)),
                "alive" => SourceActionValue.Flag(_facts.Alive ?? throw Missing(op)),
                "roundstate" => new(_facts.RoundState ?? throw Missing(op)),
                "id" => new(_facts.NativeActorId is int actorId && actorId>=0?actorId:throw Missing(op)),
                "palno" => new(_facts.PalNo ?? throw Missing(op)), "gametime" => new(_facts.GameTime ?? throw Missing(op)),
                "p2name" => SourceActionValue.Literal(Opponent.Name??throw Missing(op)),
                "p2movetype" => SourceActionValue.Literal(Opponent.MoveType),
                "p2statetype" => SourceActionValue.Literal(Opponent.StateType),
                "p2stateno" => new(_facts.ThrowAuthority?.DelayedCarry!=null?_facts.PositiveTargetTransfer?.State??Opponent.State:Opponent.State), "p2life" => new(Opponent.Life),
                "ishelper" => SourceActionValue.Flag(_facts.HelperContext!=null),
                "teamside" => new(_facts.TeamSide is >=0 and <=2 ?_facts.TeamSide.Value:throw Missing(op)),
                "numpartner" => new(_facts.NumPartner is >=0 ?_facts.NumPartner.Value:throw Missing(op)),
                "numenemy" => new(_facts.NumEnemy is >=0?_facts.NumEnemy.Value:throw Missing(op)),
                "teammode" => SourceActionValue.Literal(_facts.TeamMode is {} mode&&Enum.IsDefined(mode)?mode.ToString().ToLowerInvariant():throw Missing(op)),
                "drawgame" => SourceActionValue.Flag(_facts.RoundState is >=0 and <3?false:_facts.DrawGame??throw Missing(op)),
                "hitover" => SourceActionValue.Flag(_facts.Reaction is {} reaction ? reaction.HitTime<0 : _facts.HitOver??throw Missing(op)),
                "hitshakeover" => SourceActionValue.Flag(Reaction().ShakeTime<=0),
                "inguarddist" => SourceActionValue.Flag(_facts.GroundGuard?.InGuardDistance??throw Missing(op)),
                "hitfall" => SourceActionValue.Flag(Reaction().Fall),
                "canrecover"=>SourceActionValue.Flag(Reaction().FallFacts is {} fall&&fall.Recover&&fall.Elapsed>=fall.RecoverTime),
                "mugenversionmajor"=>new(_bank.TruncatesDistance?0:1),
                "local.ateq0orsv0"=>_fallLocal??throw Missing(op),
                "ghv.fall.yvel"=>SourceActionValue.Number(Reaction().FallFacts?.YVelocity??throw Missing(op)),
                "ghv.fall.recover"=>SourceActionValue.Flag(Reaction().FallFacts?.Recover??throw Missing(op)),
                "ghv.animtype"=>new(Reaction().AnimType), "ghv.groundtype"=>new(Reaction().GroundType), "ghv.airtype"=>new(Reaction().AirType),
                "ghv.damage"=>new(Reaction().Damage), "ghv.hitshaketime"=>new(Reaction().ShakeTime),
                "ghv.hittime"=>new(Reaction().HitTime), "ghv.slidetime"=>new(Reaction().SlideTime),
                "ghv.ctrltime"=>new(Reaction().ControlTime), "ghv.xvel"=>SourceActionValue.Number(Reaction().XVelocity),
                "ghv.yvel"=>SourceActionValue.Number(Reaction().YVelocity), "ghv.xaccel"=>SourceActionValue.Number(Reaction().XAcceleration),
                "ghv.yaccel"=>SourceActionValue.Number(Reaction().YAcceleration), "ghv.guarded"=>SourceActionValue.Flag(Reaction().Guarded),
                "ghv.fall"=>SourceActionValue.Flag(Reaction().Fall),
                "win" => SourceActionValue.Flag(_facts.Win??throw Missing(op)),
                "winko" => SourceActionValue.Flag(_facts.WinKo??throw Missing(op)),
                "lose" => SourceActionValue.Flag(_facts.Lose??throw Missing(op)),
                "matchover" => SourceActionValue.Flag(_facts.MatchOver??throw Missing(op)), "pos x" => SourceActionValue.Number(_x - _facts.CameraX), "pos y" => SourceActionValue.Number(_y),
                "vel x" => SourceActionValue.Number(_vx), "vel y" => SourceActionValue.Number(_vy),
                "p2dist x" => SourceActionValue.Number(Distance(true)), "p2bodydist x" => SourceActionValue.Number(Distance(true, true)),
                "p2dist y" or "p2bodydist y" => SourceActionValue.Number(Distance(false)),
                _ => throw Missing(op)
            };
        }

        private SourceActionReactionFacts Reaction()=>_facts.Reaction??throw Missing("GetHitVar reaction clock");

        private SourceActionValue Write(string key, SourceActionValue value, bool add)
        {
            if (!Register(key, out bool real, out int index)) throw new InvalidOperationException("Unbound register.");
            if (real)
            {
                float before = add ? Symbol(key).AsFloat : 0f;
                var next = SourceActionValue.Number(add ? before + value.AsFloat : value.AsFloat);
                _floats[index] = next.AsFloat;
                return next;
            }
            if (add && !_variables.ContainsKey(key)){if(key.StartsWith("sysvar(",StringComparison.Ordinal))_variables[key]=0;else throw Missing(key);}
            SourceControllerProgram.WriteVariable(_variables, key, value.AsInt, add);
            return new(_variables[key]);
        }

        private bool MatchAttribute(int mask)
        {
            if (_moveType != "A") return false;
            if (!_hitKnown) throw Missing("previous HitDef");
            if (_active == null) return false;
            string attr = _active.Values["attr"].Text!;
            // CNS uses only the last posture when compiling a HitDef. In a
            // predicate the selected postures and attack classes are unions.
            int state = "SCA".IndexOf(attr[^4]);
            int category = "NSH".IndexOf(attr[^2]), attack = "ATP".IndexOf(attr[^1]);
            if (state < 0 || category < 0 || attack < 0) throw new InvalidOperationException("Invalid active attribute.");
            return (mask & (1 << state)) != 0 && (mask & (1 << (6 + 3 * category + attack))) != 0;
        }

        private static SourceActionValue Binary(string op, SourceActionValue a, SourceActionValue b)
        {
            if(a.LegacyUndefined||b.LegacyUndefined)
            {
                if(op is "&&" or "||" or "^^")return SourceActionValue.Flag(op=="&&"?a.Truth&&b.Truth:op=="||"?a.Truth||b.Truth:a.Truth!=b.Truth);
                throw new InvalidOperationException("Unproved legacy AnimElem numeric expression.");
            }
            bool real = a.Real.HasValue || b.Real.HasValue;
            if (op is "=" or "!=")
            {
                bool same = a.Text != null || b.Text != null
                    ? string.Equals(a.Text, b.Text, StringComparison.OrdinalIgnoreCase)
                    : real ? a.AsFloat == b.AsFloat : a.Integer == b.Integer;
                return SourceActionValue.Flag(same == (op == "="));
            }
            if (op == "&&") return SourceActionValue.Flag(a.Truth && b.Truth);
            if (op == "||") return SourceActionValue.Flag(a.Truth || b.Truth);
            if (op == "^^") return SourceActionValue.Flag(a.Truth != b.Truth);
            if (!real || op is "%" or "&" or "|" or "^")
                return new(SourceControllerProgram.IntegerOperation(op, a.AsInt, b.AsInt));
            float x = a.AsFloat, y = b.AsFloat;
            return op switch
            {
                "+" => SourceActionValue.Number(x + y), "-" => SourceActionValue.Number(x - y),
                "*" => SourceActionValue.Number(x * y), "/" => SourceActionValue.Number(x / y),
                "<" => SourceActionValue.Flag(x < y), ">" => SourceActionValue.Flag(x > y),
                "<=" => SourceActionValue.Flag(x <= y), ">=" => SourceActionValue.Flag(x >= y),
                _ => throw new InvalidOperationException("Unknown numeric operation.")
            };
        }

        private SourceActionValue Eval(JsonElement node)
        {
            string kind = Text(node, "kind");
            string op = node.GetProperty("value").GetString()!;
            var args = node.GetProperty("args");
            switch (kind)
            {
                case "number": return Numeric(op);
                case "string": return SourceActionValue.Literal(op);
                case "symbol": return Symbol(op);
                case "unresolved": throw new InvalidOperationException(op);
                case "parent-animelem":
                    return (_facts.HelperContext?.ParentAnimElem??throw Missing("parent AIR controller phase"))(Eval(args[0]).AsInt);
                case "legacy-animelem":
                    int elem=Eval(args[0]).AsInt;
                    if(elem<=0)throw new InvalidOperationException("Invalid legacy AnimElem index.");
                    // Native compiler's OC_jsf8 skips comparison on the undefined
                    // result. Do not let numeric conversion turn it into element zero.
                    if(!Air.ContainsElement(elem))return new SourceActionValue(){LegacyUndefined=true};
                    return Binary(op,new(Air.ElementTime(_airTime,elem)),Eval(args[1]));
                case "hitdefattr": return SourceActionValue.Flag(MatchAttribute(int.Parse(op, CultureInfo.InvariantCulture)));
                case "subject-command":
                    var subject=op=="root"?_facts.HelperContext?.Root():_facts.HelperContext?.Parent();
                    return SourceActionValue.Flag((subject?.Commands??throw Missing(op+",command")).Contains(Text(args[0],"value"),StringComparer.Ordinal));
                case "command": return SourceActionValue.Flag(
                    (_facts.Commands ?? throw Missing("command clock")).Contains(op, StringComparer.Ordinal));
                case "assign": return Write(Text(args[0], "value"), Eval(args[1]), false);
            }
            // Direct native AnimElemTime outside the known AIR element table
            // returns Undefined; numeric comparisons convert it to 0. Legacy
            // AnimElem still uses its own old checked path. Missing AIR remains a gap.
            SourceActionValue CompareOperand(JsonElement operand)
            {
                if(Text(operand,"kind")=="call"&&Text(operand,"value")=="animelemtime-direct")
                {
                    int element=Eval(operand.GetProperty("args")[0]).AsInt;
                    return new(Air.ContainsElement(element)?Air.ElementTime(_airTime,element):0);
                }
                return Eval(operand);
            }
            bool comparison=kind=="binary"&&op is "=" or "!=" or "<" or ">" or "<=" or ">=";
            var x = comparison?CompareOperand(args[0]):Eval(args[0]);
            switch (kind)
            {
                case "unary":
                    return op switch
                    {
                        "!" => x.LegacyUndefined?x:SourceActionValue.Flag(!x.Truth), "~" => new(~x.AsInt),
                        "-" => x.Real.HasValue ? SourceActionValue.Number(-x.AsFloat) : new(checked(-x.AsInt)),
                        _ => x
                    };
                // Numbered clauses short-circuit. A classic CNS expression within one
                // clause evaluates both operands, including writes or Random draws.
                case "group":
                    return SourceActionValue.Flag(op == "&&" ? x.Truth && Eval(args[1]).Truth : x.Truth || Eval(args[1]).Truth);
                case "binary": return Binary(op, x, comparison?CompareOperand(args[1]):Eval(args[1]));
                case "subject": return Peer(op, x.AsInt, Text(args[1], "value"));
                case "interval":
                    var low = Eval(args[1]);
                    var high = Eval(args[2]);
                    if (low.Real.HasValue || high.Real.HasValue) x = SourceActionValue.Number(x.AsFloat);
                    bool inside = Binary(op[^2] == '[' ? ">=" : ">", x, low).Truth &&
                        Binary(op[^1] == ']' ? "<=" : "<", x, high).Truth;
                    return SourceActionValue.Flag(inside != op.StartsWith('!'));
                case "call":
                    switch (op)
                    {
                        case "native-float-power":
                            float powBase=x.AsFloat, exponent=Eval(args[1]).AsFloat;
                            double precise=powBase;
                            // Match pinned native Pow fast paths and float32 boundary.
                            float result=exponent switch
                            {0=>1,1=>powBase,2=>powBase*powBase,3=>(float)(precise*precise*precise),
                             4=>(float)((precise*precise)*(precise*precise)),_ => (float)Math.Pow(precise,exponent)};
                            return SourceActionValue.Number(result);
                        case "cond": return Eval(args[x.Truth ? 1 : 2]);
                        case "ifelse":
                            var yes = Eval(args[1]);
                            var no = Eval(args[2]);
                            return x.Truth ? yes : no;
                        case "animelemtime-direct": case "animelemtime": return new(Air.ElementTime(_airTime, x.AsInt));
                        case "animelemno": return new(Air.ElementNo(_airTime, _airElement, x.AsInt));
                        case "animexist":
                        case "selfanimexist":
                            var inventory=op=="animexist"?AirBank:_bank;
                            if (x.AsInt < 0 || inventory.RejectedAnimations.ContainsKey(x.AsInt))
                                throw new InvalidOperationException("Unproved AIR existence.");
                            return SourceActionValue.Flag(inventory._air.ContainsKey(x.AsInt));
                        case "min":
                        case "max":
                            float rhs = Eval(args[1]).AsFloat;
                            return SourceActionValue.Number((op == "min" ? x.AsFloat <= rhs : x.AsFloat >= rhs) ? x.AsFloat : rhs);
                        case "ishelper":
                            if(x.AsInt<0)throw Missing("legacy negative IsHelper selector");
                            return SourceActionValue.Flag(_facts.HelperContext?.ScriptId==x.AsInt);
                        case "numhelper": case "numexplod": case "numtarget": case "numprojid":
                            return Count(op, x.AsInt);
                        case "floor": return x.Real.HasValue ? new(checked((int)MathF.Floor(x.AsFloat))) : x;
                        case "ceil": return x.Real.HasValue ? new(checked((int)MathF.Ceiling(x.AsFloat))) : x;
                        case "abs": return x.Real.HasValue ? SourceActionValue.Number(Math.Abs(x.AsFloat)) : new(Math.Abs(x.AsInt));
                        case "sin": return SourceActionValue.Number((float)Math.Sin(x.Real.HasValue?(double)x.AsFloat:(double)x.AsInt));
                    }
                    break;
            }
            throw new InvalidOperationException("Unsupported expression " + op);
        }
    }
}

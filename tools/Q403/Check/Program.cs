using System.Text.Json;
using NewKOF.BattleCore.Combat;
static void Need(bool ok,string msg){if(!ok)throw new Exception(msg);}
static JsonElement Row(int offset)
{
    using var doc=JsonDocument.Parse("""
        {"line":1,"ignoreHitPause":false,"gap":"","all":[],"groups":[[{"kind":"interval","value":"=[]","args":[{"kind":"call","value":"animelemno","args":[{"kind":"number","value":"OFFSET","args":[]}]},{"kind":"number","value":"6","args":[]},{"kind":"number","value":"7","args":[]}]}]],"effect":{"kind":"changestate","destination":{"kind":"number","value":"1710","args":[]}}}
        """.Replace("OFFSET",offset.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    return doc.RootElement.Clone();
}
static SourceRouteChoice Read(int offset,int? elem)
    =>SourceOrderedSelection.EvaluateRows([Row(offset)],[],new SourceRouteFacts(new Dictionary<string,int>(),new Dictionary<string,float>(),new Dictionary<string,string>(),false,true,true,false){LiveInteger=k=>k=="animelemno(0)"?elem:null},false,-1);
Need(Read(0,6) is {Status:SourceRouteStatus.Selected,State:1710},"current native AIR element 6 must select");
Need(Read(0,7) is {Status:SourceRouteStatus.Selected,State:1710},"current native AIR element 7 must select");
Need(Read(0,5).Status==SourceRouteStatus.None,"element 5 must not select");
Need(Read(0,null).Status==SourceRouteStatus.Refused,"missing host AIR fact must refuse");
Need(Read(1,6).Status==SourceRouteStatus.Refused,"unproved offset must refuse");
Console.WriteLine("PASS exact zero-offset element selector");

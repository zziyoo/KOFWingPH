using System.Text.Json;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Presentation;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: CharacterImportValidator <new import output directory>");
    return 2;
}
string directory=Path.GetFullPath(args[0]);
var options=new JsonSerializerOptions { WriteIndented=true };
var issues=new List<string>();
bool loaded=false;
int moveCount=0,commandCount=0;
using var report=JsonDocument.Parse(File.ReadAllText(Path.Combine(directory,"import-report.json")));
int gapCount=report.RootElement.GetProperty("gaps").GetArrayLength();
string sourceStatus=report.RootElement.GetProperty("status").GetString()!;
try
{
    var authored=FighterAuthoring.Load(File.ReadAllText(Path.Combine(directory,"fighter.json")),"import/fighter.json");
    if (!authored.Ok) issues.Add($"{authored.Diagnostic?.FieldPath}: {authored.Diagnostic?.Reason}");
    else
    {
        var view=authored.View!;
        moveCount=view.Moves.Length;commandCount=view.Commands.Length;
        using var bindingJson=JsonDocument.Parse(File.ReadAllText(Path.Combine(directory,"binding.json")));
        string visualId=bindingJson.RootElement.GetProperty("visualId").GetString()!;
        var binding=SpriteBinding.Parse(bindingJson.RootElement.GetRawText(),visualId);
        var fighter=NewKOF.BattleCore.Data.FighterDataLoader.LoadDocument(
            File.ReadAllText(Path.Combine(directory,"fighter.json")),"import/fighter.json").Definition;
        var rows=MoveListBuilder.BuildRows(new FightRoster(fighter,fighter),0);
        if (rows.Count!=moveCount) issues.Add("Move list does not cover every generated MoveDefinition.");
        File.WriteAllText(Path.Combine(directory,"authoring-view.json"),view.ToJson());
        // Separate test roster only. The production roster is never opened or edited.
        string preview=Path.Combine(directory,"isolated-test-roster.json");
        File.WriteAllText(preview,JsonSerializer.Serialize(new {
            schemaVersion=1, characters=new[] { new {
                fighterId=fighter.FighterId,displayName="IMPORT VALIDATION",displayNameZh="导入验证",
                subtitle="INCOMPLETE UNTIL ACCEPTED",subtitleZh="隔离验证 · 未验收",mode="Import test",
                fighterPath=Path.Combine(directory,"fighter.json").Replace('\\','/'),
                visualId,portrait="",fullBody="",hidden=false
            }}
        },options));
        loaded=true;
    }
}
catch (Exception error) when (error is ArgumentException or JsonException or InvalidOperationException)
{
    issues.Add(error.Message);
}
var validation=new { runtimeLoaderAndEditorValid=loaded,moveCount,commandCount,gapCount,sourceStatus,
    releaseAccepted=false,assetValidation="Required separately against the authorized visual export.",issues };
File.WriteAllText(Path.Combine(directory,"validation.json"),JsonSerializer.Serialize(validation,options));
Console.WriteLine(JsonSerializer.Serialize(validation,options));
return loaded && issues.Count==0 && gapCount==0 &&
    sourceStatus is "converted-pending-runtime-validation" or "complete-in-profile-pending-runtime-validation" ? 0 : 1;

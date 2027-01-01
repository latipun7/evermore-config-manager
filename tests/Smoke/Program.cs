using Evermore.ConfigManager.Core;

if (!RunnerTests.Run()) return 1;
return SmokeRunner.Run(RunSuite, Console.Error);

void RunSuite()
{
    var model = new MainViewModel();
    if (model.FilePath != null || model.FileName != "No file selected")
        throw new InvalidOperationException("Unexpected initial selection.");

    var changes = new List<string?>();
    model.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
    var path = Path.Combine("sample", "settings.ini");
    model.SelectFile(path);
    model.SelectFile(path);
    if (model.FileName != "settings.ini" || model.FilePath != path ||
        !changes.SequenceEqual(["FilePath", "FileName"]))
        throw new InvalidOperationException("Selection or change notifications failed.");

    Console.WriteLine("File selection smoke test passed.");
    CharacterTests.Run();
    AuditTests.Run(args);
    PrivacyTests.Run();
    ArchiveTests.Run();
    RestoreTests.Run();

    var original = """{"Name":"café","Group":{"Enabled":true,"Options":[0.50,null,1e-9]}, /* keep */}""";
    var draft = new SettingsDraft(original);
    var enabled = draft.Fields.Single(f => f.Label == "Group › Enabled");
    enabled.Value = "false";
    var number = draft.Fields.Single(f => f.Label.EndsWith("[0]"));
    number.Value = "1,5";
    if (number.Valid) throw new InvalidOperationException("Invalid decimal accepted.");
    number.Value = "-1.25";
    if (draft.Render() != original.Replace("true", "false").Replace("0.50", "-1.25"))
        throw new InvalidOperationException("Unexpected changes outside edited tokens.");
    enabled.Reset();
    number.Reset();
    if (draft.Render() != original) throw new InvalidOperationException("Undo failed.");
    draft.Fields[0].Value = "a\"b";
    if (!Snapshot.IsValid(System.Text.Encoding.UTF8.GetBytes(draft.Render())))
        throw new InvalidOperationException("String escaping failed.");
    Console.WriteLine("Visual settings draft, nested edits, validation and undo passed.");
}

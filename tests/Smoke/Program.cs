using Evermore.ConfigManager.Core;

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
AuditTests.Run(args);
PrivacyTests.Run();
ArchiveTests.Run();
RestoreTests.Run();

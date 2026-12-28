// Checks the game's data sheets before the game loads them.
// Usage: dotnet run --project tools/DataCheck -- [data folder, default game/data]
using Shaolin36.Core.Brains;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using Shaolin36.Core.Runs;

Console.OutputEncoding = System.Text.Encoding.UTF8;

var dir = args.Length > 0 ? args[0] : Path.Combine("game", "data");
var techniquesPath = Path.Combine(dir, "techniques.csv");
var rulesPath = Path.Combine(dir, "rules.csv");
var feelPath = Path.Combine(dir, "feel.csv");
var brainsPath = Path.Combine(dir, "brains.csv");
var runPath = Path.Combine(dir, "run.csv");
var posesPath = Path.Combine(dir, "poses.csv");
var upgradesPath = Path.Combine(dir, "upgrades.csv");
var knacksPath = Path.Combine(dir, "knacks.csv");
var handsPath = Path.Combine(dir, "hands.csv");
var facePath = Path.Combine(dir, "face.csv");
var soundsPath = Path.Combine(dir, "sounds.csv");
var inkPath = Path.Combine(dir, "ink.csv");
var shotsPath = Path.Combine(dir, "shots.csv");
var duelCameraPath = Path.Combine(dir, "duel_camera.csv");
// The sound files: game/audio/, beside game/data/.
var audioDir = Path.Combine(dir, "..", "audio");
int problems = 0;

foreach (var path in new[] { techniquesPath, rulesPath, feelPath, brainsPath, runPath, posesPath, upgradesPath, knacksPath, handsPath, facePath, soundsPath, inkPath, shotsPath })
{
    if (File.Exists(path)) continue;
    Console.Error.WriteLine($"FAIL: {path} not found");
    return 2;
}

var techniques = TechniqueCsv.Parse(File.ReadAllText(techniquesPath));
foreach (var error in techniques.Errors) Console.Error.WriteLine($"{techniquesPath}: {error}");
problems += techniques.Errors.Count;
// Chan's 三路: every move of the game that hits says where it lands.
foreach (var t in techniques.Techniques.Where(t => t.ReachCm > 0 && !t.HasHeight))
{
    Console.Error.WriteLine($"{techniquesPath}: {t.Id}: it hits, so it needs a 'height' (上路 high, 中路 mid or 下路 low)");
    problems++;
}

var rules = RulesCsv.Parse(File.ReadAllText(rulesPath));
foreach (var error in rules.Errors) Console.Error.WriteLine($"{rulesPath}: {error}");
problems += rules.Errors.Count;

var feel = FeelCsv.Parse(File.ReadAllText(feelPath));
foreach (var error in feel.Errors) Console.Error.WriteLine($"{feelPath}: {error}");
problems += feel.Errors.Count;

var brains = BrainCsv.Parse(File.ReadAllText(brainsPath));
foreach (var error in brains.Errors) Console.Error.WriteLine($"{brainsPath}: {error}");
problems += brains.Errors.Count;

var run = RunCsv.Parse(File.ReadAllText(runPath));
foreach (var error in run.Errors) Console.Error.WriteLine($"{runPath}: {error}");
problems += run.Errors.Count;
if (run.Ok && techniques.Ok && brains.Ok)
{
    var runErrors = run.Sheet!.Check(new TechniqueBook(techniques.Techniques), brains.Sheet!);
    foreach (var error in runErrors) Console.Error.WriteLine($"{runPath}: {error}");
    problems += runErrors.Count;
}

var upgrades = UpgradeCsv.Parse(File.ReadAllText(upgradesPath));
foreach (var error in upgrades.Errors) Console.Error.WriteLine($"{upgradesPath}: {error}");
problems += upgrades.Errors.Count;
if (upgrades.Ok && techniques.Ok)
{
    var upgradeErrors = upgrades.Sheet!.Check(new TechniqueBook(techniques.Techniques));
    foreach (var error in upgradeErrors) Console.Error.WriteLine($"{upgradesPath}: {error}");
    problems += upgradeErrors.Count;
}

var knacks = KnackCsv.Parse(File.ReadAllText(knacksPath));
foreach (var error in knacks.Errors) Console.Error.WriteLine($"{knacksPath}: {error}");
problems += knacks.Errors.Count;
if (knacks.Ok)
{
    var knackErrors = knacks.Sheet!.Check();
    foreach (var error in knackErrors) Console.Error.WriteLine($"{knacksPath}: {error}");
    problems += knackErrors.Count;
}

var poses = PoseCsv.Parse(File.ReadAllText(posesPath));
foreach (var error in poses.Errors) Console.Error.WriteLine($"{posesPath}: {error}");
problems += poses.Errors.Count;
if (poses.Ok && techniques.Ok)
{
    var poseErrors = poses.Sheet!.Check(techniques.Techniques);
    foreach (var error in poseErrors) Console.Error.WriteLine($"{posesPath}: {error}");
    problems += poseErrors.Count;
}

var hands = HandCsv.Parse(File.ReadAllText(handsPath));
foreach (var error in hands.Errors) Console.Error.WriteLine($"{handsPath}: {error}");
problems += hands.Errors.Count;
if (hands.Ok)
{
    var handErrors = hands.Sheet!.Check();
    foreach (var error in handErrors) Console.Error.WriteLine($"{handsPath}: {error}");
    problems += handErrors.Count;
    if (poses.Ok)
    {
        var poseHandErrors = poses.Sheet!.CheckHands(hands.Sheet);
        foreach (var error in poseHandErrors) Console.Error.WriteLine($"{posesPath}: {error}");
        problems += poseHandErrors.Count;
    }
}

var face = FaceCsv.Parse(File.ReadAllText(facePath));
foreach (var error in face.Errors) Console.Error.WriteLine($"{facePath}: {error}");
problems += face.Errors.Count;

// Chan's recorded sounds: every file there, every id one the game plays, every recorded feel sound with a file.
var sounds = SoundCsv.Parse(File.ReadAllText(soundsPath));
foreach (var error in sounds.Errors) Console.Error.WriteLine($"{soundsPath}: {error}");
problems += sounds.Errors.Count;
if (sounds.Ok)
{
    foreach (var f in sounds.Sheet!.All.Where(f => !File.Exists(Path.Combine(audioDir, f.File))))
    {
        Console.Error.WriteLine($"{soundsPath}: {f.Id}: {f.File} is not in {audioDir}");
        problems++;
    }
    if (techniques.Ok && feel.Ok)
    {
        var soundErrors = sounds.Sheet.Check(techniques.Techniques, feel.Sheet!);
        foreach (var error in soundErrors) Console.Error.WriteLine($"{soundsPath}: {error}");
        problems += soundErrors.Count;
    }
}

var ink = InkCsv.Parse(File.ReadAllText(inkPath));
foreach (var error in ink.Errors) Console.Error.WriteLine($"{inkPath}: {error}");
var shots = CameraShotCsv.Parse(File.ReadAllText(shotsPath));
foreach (var error in shots.Errors) Console.Error.WriteLine($"{shotsPath}: {error}");
problems += shots.Errors.Count;
var duelCamera = DuelCameraCsv.Parse(File.ReadAllText(duelCameraPath));
foreach (var error in duelCamera.Errors) Console.Error.WriteLine($"{duelCameraPath}: {error}");
problems += duelCamera.Errors.Count;
problems += ink.Errors.Count;

if (problems > 0)
{
    Console.Error.WriteLine($"FAIL: {problems} problem(s) in {dir}");
    return 1;
}

Console.WriteLine($"OK: {techniques.Techniques.Count} techniques in {techniquesPath}");
Console.WriteLine($"OK: {Rules.Keys.Length} rules in {rulesPath}");
Console.WriteLine($"OK: {FeelSheet.EventNames.Count} feel events in {feelPath}");
Console.WriteLine($"OK: {run.Sheet!.Fights} fights in {runPath}");
Console.WriteLine($"OK: {poses.Sheet!.Count} poses in {posesPath}");
Console.WriteLine($"OK: {hands.Sheet!.Count} hand forms in {handsPath} ({string.Join(", ", hands.Sheet.Forms.Select(f => f.Name))})");
Console.WriteLine($"OK: {face.Sheet!.Count} face controls in {facePath} ({face.Sheet.Edited} set away from the model as made)");
var built = upgrades.Sheet!.Options.Count(o => o.IsBuilt);
Console.WriteLine($"OK: {upgrades.Sheet.Options.Count} skill options in {upgradesPath} ({built} built so far)");
Console.WriteLine($"OK: {knacks.Sheet!.All.Count} 窍门 in {knacksPath} ({knacks.Sheet.All.Count(k => k.IsBuilt)} built so far)");
Console.WriteLine($"OK: {brains.Sheet!.Styles.Count} brains in {brainsPath} ({string.Join(", ", brains.Sheet.Styles.Select(b => b.Id))})");
Console.WriteLine($"OK: {sounds.Sheet!.All.Count} sound files in {soundsPath} ({string.Join(", ", sounds.Sheet.All.Select(f => f.Id).Distinct())})");
Console.WriteLine($"OK: {ink.Sheet!.Rows.Count} ink marks in {inkPath}");
Console.WriteLine($"OK: {shots.Sheet!.All.Count} camera angles in {shotsPath}");

// Tuning aid: how forgiving each string is.
var byId = techniques.Techniques.ToDictionary(t => t.Id);
var starts = techniques.Techniques.Where(t => t.HasNext && !techniques.Techniques.Any(o => o.Next == t.Id));
foreach (var t in starts)
    Console.WriteLine($"  {t.Id} string: every hit stays in reach (with step-in and knockback) if it starts {t.StringReachFrom(id => byId.GetValueOrDefault(id))} cm away or closer");
foreach (var t in techniques.Techniques.Where(t => t.HasNext))
{
    var next = byId[t.Next];
    int link = t.LinkFramesInto(next);
    var verdict = t.Ready ? "a ready stance: no hit to link from, it waits for the press"
        : link > 0
        ? $"links if chained within the first {link} of {t.ChainWindowFrames} chain frames"
        : "never links: the defender always gets a gap";
    Console.WriteLine($"  {t.Id} -> {next.Id}: {verdict}");
}

return 0;

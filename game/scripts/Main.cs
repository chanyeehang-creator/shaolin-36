using System.Linq;
using Godot;
using Shaolin36.Core;
using Shaolin36.Core.Brains;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Looks;
using Shaolin36.Core.Poses;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// Boot scene: loads the data sheets through the core library and opens the
/// playtest <see cref="Arena"/>. Run with "-- --smoke" to load the data, run a short
/// fight with no screen, report and quit (used by CI and the headless boot check).
/// </summary>
public partial class Main : Node3D
{
    private const string TechniquesPath = "res://data/techniques.csv";
    private const string RulesPath = "res://data/rules.csv";
    private const string FeelPath = "res://data/feel.csv";
    private const string BrainsPath = "res://data/brains.csv";
    private const string RunPath = "res://data/run.csv";
    private const string PosesPath = "res://data/poses.csv";
    private const string UpgradesPath = "res://data/upgrades.csv";
    private const string KnacksPath = "res://data/knacks.csv";
    private const string HandsPath = "res://data/hands.csv";
    private const string FacePath = "res://data/face.csv";
    private const string SoundsPath = "res://data/sounds.csv";
    private const string InkPath = "res://data/ink.csv";
    private const string ShotsPath = "res://data/shots.csv";
    private const string DuelCameraPath = "res://data/duel_camera.csv";

    /// <summary>The game's name on its window (Chan, 2026-12-22). project.godot keeps the English name: the saved settings' folder
    /// is named after it.</summary>
    private const string WindowTitle = "少林卅六";

    public override void _Ready()
    {
        GetWindow().Title = WindowTitle;
        bool smoke = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--smoke") >= 0;

        var result = TechniqueCsv.Parse(FileAccess.GetFileAsString(TechniquesPath) ?? string.Empty);
        foreach (var error in result.Errors) GD.PushError($"{TechniquesPath}: {error}");
        var rules = RulesCsv.Parse(FileAccess.GetFileAsString(RulesPath) ?? string.Empty);
        foreach (var error in rules.Errors) GD.PushError($"{RulesPath}: {error}");
        var feel = FeelCsv.Parse(FileAccess.GetFileAsString(FeelPath) ?? string.Empty);
        foreach (var error in feel.Errors) GD.PushError($"{FeelPath}: {error}");
        var brains = BrainCsv.Parse(FileAccess.GetFileAsString(BrainsPath) ?? string.Empty);
        foreach (var error in brains.Errors) GD.PushError($"{BrainsPath}: {error}");
        var run = RunCsv.Parse(FileAccess.GetFileAsString(RunPath) ?? string.Empty);
        foreach (var error in run.Errors) GD.PushError($"{RunPath}: {error}");
        var runErrors = run.Ok && result.Ok && brains.Ok
            ? run.Sheet!.Check(new TechniqueBook(result.Techniques), brains.Sheet!)
            : new System.Collections.Generic.List<string>();
        foreach (var error in runErrors) GD.PushError($"{RunPath}: {error}");
        var poses = PoseCsv.Parse(FileAccess.GetFileAsString(PosesPath) ?? string.Empty);
        foreach (var error in poses.Errors) GD.PushError($"{PosesPath}: {error}");
        var poseErrors = poses.Ok && result.Ok ? poses.Sheet!.Check(result.Techniques) : new System.Collections.Generic.List<string>();
        foreach (var error in poseErrors) GD.PushError($"{PosesPath}: {error}");
        var upgrades = UpgradeCsv.Parse(FileAccess.GetFileAsString(UpgradesPath) ?? string.Empty);
        foreach (var error in upgrades.Errors) GD.PushError($"{UpgradesPath}: {error}");
        var upgradeErrors = upgrades.Ok && result.Ok
            ? upgrades.Sheet!.Check(new TechniqueBook(result.Techniques))
            : new System.Collections.Generic.List<string>();
        foreach (var error in upgradeErrors) GD.PushError($"{UpgradesPath}: {error}");
        var knacks = KnackCsv.Parse(FileAccess.GetFileAsString(KnacksPath) ?? string.Empty);
        foreach (var error in knacks.Errors) GD.PushError($"{KnacksPath}: {error}");
        var knackErrors = knacks.Ok ? knacks.Sheet!.Check() : new System.Collections.Generic.List<string>();
        foreach (var error in knackErrors) GD.PushError($"{KnacksPath}: {error}");
        var hands = HandCsv.Parse(FileAccess.GetFileAsString(HandsPath) ?? string.Empty);
        foreach (var error in hands.Errors) GD.PushError($"{HandsPath}: {error}");
        var handErrors = hands.Ok ? hands.Sheet!.Check() : new System.Collections.Generic.List<string>();
        if (hands.Ok && poses.Ok) handErrors.AddRange(poses.Sheet!.CheckHands(hands.Sheet!));
        foreach (var error in handErrors) GD.PushError($"{HandsPath} / {PosesPath}: {error}");
        var face = FaceCsv.Parse(FileAccess.GetFileAsString(FacePath) ?? string.Empty);
        foreach (var error in face.Errors) GD.PushError($"{FacePath}: {error}");
        var sounds = SoundCsv.Parse(FileAccess.GetFileAsString(SoundsPath) ?? string.Empty);
        foreach (var error in sounds.Errors) GD.PushError($"{SoundsPath}: {error}");
        var soundErrors = sounds.Ok && result.Ok && feel.Ok
            ? sounds.Sheet!.Check(result.Techniques, feel.Sheet!)
            : new System.Collections.Generic.List<string>();
        if (sounds.Ok)
            foreach (var f in sounds.Sheet!.All)
                if (!ResourceLoader.Exists("res://audio/" + f.File)) soundErrors.Add($"{f.Id}: res://audio/{f.File} is missing");
        foreach (var error in soundErrors) GD.PushError($"{SoundsPath}: {error}");

        var ink = InkCsv.Parse(FileAccess.GetFileAsString(InkPath) ?? string.Empty);
        foreach (var error in ink.Errors) GD.PushError($"{InkPath}: {error}");
        var shots = CameraShotCsv.Parse(FileAccess.GetFileAsString(ShotsPath) ?? string.Empty);
        foreach (var error in shots.Errors) GD.PushError($"{ShotsPath}: {error}");
        var duelCamera = DuelCameraCsv.Parse(FileAccess.GetFileAsString(DuelCameraPath) ?? string.Empty);
        foreach (var error in duelCamera.Errors) GD.PushError($"{DuelCameraPath}: {error}");

        bool ok = ink.Ok && shots.Ok && duelCamera.Ok && result.Ok && rules.Ok && feel.Ok && brains.Ok && run.Ok && runErrors.Count == 0 && poses.Ok && poseErrors.Count == 0
            && upgrades.Ok && upgradeErrors.Count == 0 && knacks.Ok && knackErrors.Count == 0 && hands.Ok && handErrors.Count == 0 && face.Ok
            && sounds.Ok && soundErrors.Count == 0;
        int problems = result.Errors.Count + rules.Errors.Count + feel.Errors.Count + brains.Errors.Count + run.Errors.Count + runErrors.Count + poses.Errors.Count + poseErrors.Count
            + upgrades.Errors.Count + upgradeErrors.Count + knacks.Errors.Count + knackErrors.Count + hands.Errors.Count + handErrors.Count + face.Errors.Count
            + sounds.Errors.Count + soundErrors.Count + ink.Errors.Count + shots.Errors.Count + duelCamera.Errors.Count;
        var summary = ok
            ? $"Shaolin 36 · {result.Techniques.Count} techniques, {Rules.Keys.Length} rules, {FeelSheet.EventNames.Count} feel events, {brains.Sheet?.Styles.Count} opponent brains and a {run.Sheet?.Fights}-fight run, {upgrades.Sheet?.Options.Count} skill options, {knacks.Sheet?.All.Count} 窍门, {poses.Sheet?.Count} poses, {hands.Sheet?.Count} hand forms, {face.Sheet?.Count} face controls and {sounds.Sheet?.All.Count} sound files loaded · sim {Sim.TicksPerSecond} Hz"
            : $"Data check failed: {problems} problem(s), see the Output panel";
        GD.Print(summary);

        if (!ok)
        {
            if (smoke)
            {
                GD.Print("SMOKE FAIL");
                GetTree().Quit(1);
                return;
            }
            ShowError(summary);
            return;
        }

        // "-- --pose-shots <folder> [pose or technique names...]": render poses (or a string, frame by frame) to pictures and quit (scripts\pose-shots.bat).
        // Add "--model" to film the hero's 3D model instead of the stick figure.
        var userArgs = OS.GetCmdlineUserArgs();
        bool withModel = System.Array.IndexOf(userArgs, "--model") >= 0;
        userArgs = System.Array.FindAll(userArgs, a => a != "--model");
        // "--hero <file.glb>" (with any of the below, or the game): the hero's model from that file instead of the game's own,
        // to try a model (a new head) before it goes in the game. face.csv is left off it.
        int heroAt = System.Array.IndexOf(userArgs, "--hero");
        if (heroAt >= 0 && heroAt + 1 < userArgs.Length)
        {
            FighterModel.HeroPath = userArgs[heroAt + 1];
            userArgs = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(userArgs[..heroAt], userArgs[(heroAt + 2)..]));
        }
        // "--size <pct>" (with --pose-shots): film the fighter that much bigger, as brains.csv size makes an opponent (115: the monk).
        int sizeAt = System.Array.IndexOf(userArgs, "--size");
        if (sizeAt >= 0 && sizeAt + 1 < userArgs.Length && int.TryParse(userArgs[sizeAt + 1], out int sizePct))
        {
            PoseShots.FilmSizePct = sizePct;
            userArgs = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(userArgs[..sizeAt], userArgs[(sizeAt + 2)..]));
        }
        // "-- --hand-studio [pose] [--do "commands"]": shape the 3D model's hands key by key and save them (scripts\hand-studio.bat).
        int studioAt = System.Array.IndexOf(userArgs, "--hand-studio");
        if (studioAt >= 0)
        {
            int doAt = System.Array.IndexOf(userArgs, "--do");
            var start = studioAt + 1 < userArgs.Length && !userArgs[studioAt + 1].StartsWith("--") ? userArgs[studioAt + 1] : "stance";
            var script = doAt >= 0 && doAt + 1 < userArgs.Length ? userArgs[doAt + 1] : null;
            AddChild(new HandStudio(poses.Sheet!, hands.Sheet!, result.Techniques, PosesPath, HandsPath, start, script, face.Sheet, rules.Rules));
            return;
        }
        // "-- --face-studio [--do "commands"]": basic edits to the hero's face shape, saved into face.csv (scripts\face-studio.bat).
        if (System.Array.IndexOf(userArgs, "--face-studio") >= 0)
        {
            int doAt = System.Array.IndexOf(userArgs, "--do");
            var script = doAt >= 0 && doAt + 1 < userArgs.Length ? userArgs[doAt + 1] : null;
            AddChild(new FaceStudio(poses.Sheet!, hands.Sheet!, face.Sheet!, FacePath, script));
            return;
        }
        // "-- --camera-studio [--do "commands"]": tune the big moments' camera angles, saved into shots.csv (scripts\camera-studio.bat).
        if (System.Array.IndexOf(userArgs, "--camera-studio") >= 0)
        {
            int doAt = System.Array.IndexOf(userArgs, "--do");
            var script = doAt >= 0 && doAt + 1 < userArgs.Length ? userArgs[doAt + 1] : null;
            AddChild(new CameraStudio(() => new Arena(rules.Rules!, result.Techniques, feel.Sheet!, brains.Sheet!, run.Sheet!, poses.Sheet!,
                upgrades.Sheet!, knacks.Sheet!, 1, hands.Sheet, face.Sheet, sounds.Sheet, ink.Sheet, shots.Sheet, duelCamera.Camera), shots.Sheet!, ShotsPath, script));
            return;
        }
        // "-- --room-shots [folder]": pictures of the test chamber from the fight camera, and its frame time (ChamberRoom).
        int roomAt = System.Array.IndexOf(userArgs, "--room-shots");
        if (roomAt >= 0)
        {
            var folder = roomAt + 1 < userArgs.Length ? userArgs[roomAt + 1] : "pose-shots/room";
            AddChild(new RoomShots(poses.Sheet!, hands.Sheet!, face.Sheet, rules.Rules!.ArenaWidth, rules.Rules!.BossArenaWidth, folder));
            return;
        }
        // "-- --fight-shots <folder> [scenes...] [--res WxH]": the visual update's pictures, the real arena played by a script and
        // filmed at set moments, with the check renders scripts/frame_check.py reads (scripts\fight-shots.bat).
        int fightAt = System.Array.IndexOf(userArgs, "--fight-shots");
        if (fightAt >= 0)
        {
            var rest = userArgs[(fightAt + 1)..].ToList();
            var res = new Vector2I(Brand.DesignWidth, Brand.DesignHeight);
            int resAt = rest.IndexOf("--res");
            if (resAt >= 0 && resAt + 1 < rest.Count)
            {
                var wh = rest[resAt + 1].Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h)) res = new Vector2I(w, h);
                rest.RemoveRange(resAt, 2);
            }
            // --pictures: the pictures alone, without the check renders (several times quicker).
            bool checks = !rest.Remove("--pictures");
            var folder = rest.Count > 0 ? rest[0] : "pose-shots/fight";
            AddChild(new FightShots(() => new Arena(rules.Rules!, result.Techniques, feel.Sheet!, brains.Sheet!, run.Sheet!, poses.Sheet!,
                upgrades.Sheet!, knacks.Sheet!, 1, hands.Sheet, face.Sheet, sounds.Sheet, ink.Sheet, shots.Sheet, duelCamera.Camera), folder, rest.Skip(1), res, checks));
            return;
        }
        // "-- --ink-shots <folder> [films...]": the ink marks filmed frame by frame (scripts/ink_strips.py makes strips and GIFs of them).
        int inkAt = System.Array.IndexOf(userArgs, "--ink-shots");
        if (inkAt >= 0 && inkAt + 1 < userArgs.Length)
        {
            AddChild(new InkShots(() => new Arena(rules.Rules!, result.Techniques, feel.Sheet!, brains.Sheet!, run.Sheet!, poses.Sheet!,
                upgrades.Sheet!, knacks.Sheet!, 1, hands.Sheet, face.Sheet, sounds.Sheet, ink.Sheet, shots.Sheet, duelCamera.Camera), userArgs[inkAt + 1], userArgs[(inkAt + 2)..]));
            return;
        }
        int shotsAt = System.Array.IndexOf(userArgs, "--pose-shots");
        if (shotsAt >= 0)
        {
            var folder = shotsAt + 1 < userArgs.Length ? userArgs[shotsAt + 1] : "pose-shots";
            var names = shotsAt + 2 < userArgs.Length ? userArgs[(shotsAt + 2)..] : System.Array.Empty<string>();
            AddChild(new PoseShots(poses.Sheet!, rules.Rules!, result.Techniques, folder, names, withModel ? hands.Sheet : null, face.Sheet));
            return;
        }

        // A fresh run each launch: the seed is rolled here, and every choice in the run follows from it.
        var arena = new Arena(rules.Rules!, result.Techniques, feel.Sheet!, brains.Sheet!, run.Sheet!, poses.Sheet!, upgrades.Sheet!, knacks.Sheet!, (int)(GD.Randi() & 0x7fffffff), hands.Sheet, face.Sheet, sounds.Sheet, ink.Sheet, shots.Sheet, duelCamera.Camera);
        if (smoke)
        {
            // Run a short fight with no screen: a training dummy's presses against the opponent brain.
            int hits = arena.Simulate(Sim.TicksPerSecond * 20, out int frozen);
            GD.Print($"Playtest arena: {hits} hits in 20 simulated seconds, {frozen} hit-stop ticks");
            int runHits = arena.SimulateRun(Sim.TicksPerSecond * 20, out var runSummary);
            GD.Print($"Demo run: {runHits} hits in 20 simulated seconds, {runSummary}");
            bool fought = hits > 0 && runHits > 0;
            AddChild(arena); // the menus need their page
            var menuSounds = arena.CheckMenuSounds();
            GD.Print("Menu sounds: " + (menuSounds ?? "each press plays its own"));
            arena.Free();
            // The hero's 3D model loads, with its skeleton and meshes.
            var model = FighterModel.Load(FighterModel.HeroPath, hands.Sheet, face.Sheet, out var modelProblem);
            GD.Print(model != null ? $"Hero model: {model.Describe()}" : $"Hero model failed: {modelProblem}");
            // The face controls shape its head: every control 3 mm off as a trial.
            bool faced = false;
            if (model != null)
            {
                var trial = new FaceShape(face.Sheet!.Controls);
                for (int i = 0; i < trial.Controls.Count; i++) trial.Set(i, 3);
                faced = model.ShapeFace(trial, out var faceProblem);
                GD.Print(faced ? $"Hero face: {model.HeadPoints} head points shaped by {trial.Controls.Count} controls ({face.Sheet.Edited} set in face.csv)"
                    : $"Hero face failed: {faceProblem}");
            }
            model?.Free();
            // Each enemy tier's model loads too (Chan, 2026-12-11: easy, medium, and one for the mini boss and boss).
            bool enemies = true;
            foreach (var tier in FighterModel.EnemyTiers)
            {
                var enemy = FighterModel.Load(FighterModel.EnemyPath(tier), hands.Sheet, out var enemyProblem);
                GD.Print(enemy != null ? $"Enemy model ({tier}): {enemy.Describe()}" : $"Enemy model ({tier}) failed: {enemyProblem}");
                enemies &= enemy != null;
                enemy?.Free();
            }
            // Chan's recorded sounds: every file loads; the music loops from its loop point (its import settings).
            int soundFiles = 0;
            bool soundsLoad = true;
            foreach (var f in sounds.Sheet!.All)
            {
                var stream = GD.Load<AudioStream>("res://audio/" + f.File);
                soundsLoad &= stream != null;
                if (stream != null) soundFiles++;
                if (stream is AudioStreamOggVorbis ogg && f.Id.StartsWith("music_"))
                    GD.Print($"Music ({f.Id}): {ogg.GetLength():0.0} s, " + (ogg.Loop ? $"loops back to {ogg.LoopOffset:0.000} s" : "NOT looping"));
            }
            GD.Print($"Sounds: {soundFiles} of {sounds.Sheet.All.Count} files load");
            // The game's words (game/text/strings.csv): every line there, in the game's own fonts, and every technique, level,
            // knack, door and category with its line.
            var wordProblems = WordCheck.Run(result.Techniques, upgrades.Sheet!, knacks.Sheet!, out var wordNotes);
            foreach (var note in wordNotes) GD.Print("Words: " + note);
            foreach (var problem in wordProblems) GD.Print("Words, PROBLEM: " + problem);
            bool passed = fought && menuSounds == null && model != null && faced && enemies && soundsLoad && wordProblems.Count == 0;
            GD.Print(passed ? "SMOKE OK" : "SMOKE FAIL");
            GetTree().Quit(passed ? 0 : 1);
            return;
        }

        AddChild(arena);
    }

    private void ShowError(string summary)
    {
        var hud = new CanvasLayer();
        hud.AddChild(new Label { Text = summary, Position = new Vector2(16, 16) });
        AddChild(hud);
    }
}

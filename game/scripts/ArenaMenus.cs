using System.Collections.Generic;
using System.Linq;
using Godot;
using Shaolin36.Core.Data;
using Shaolin36.Core.Feel;
using Shaolin36.Core.Fighters;
using Shaolin36.Core.Runs;

namespace Shaolin36.Game;

/// <summary>
/// The run's menu screens in the brand's look (phase 8a; brand menus/): the title with the opening theme, the pause on the Ink
/// page with the bagua, "Choose one." with its confirm step for scrolls and rewards, "Choose a button.", the chamber card before
/// a fight, and the verdict at the end. Every line is game/text/strings.csv's (Words.cs). The practice arena keeps its developer menu (Q25).
/// <para>
/// Buttons on these screens: ✕ (K, Space) or Enter chooses, ○ (L) or Esc goes back where there is a back; any other button
/// chooses too, as before. On "Choose a button." every button is the button it puts the technique on.
/// </para>
/// </summary>
public partial class Arena
{
    private MenuPage _page = null!;
    /// <summary>The playtest text's layer (the event line, the help), hidden behind the title.</summary>
    private Control _playtest = null!;

    /// <summary>The title is up (at launch, and after a run ends or is given up).</summary>
    private bool _onTitle = true;
    private int _titleRow;
    /// <summary>The confirm step is up (a scroll, a reward, abandoning the run); Back is focused instead of Confirm.</summary>
    private bool _asking, _askBack;
    private int _pauseRow;
    /// <summary>Browsing your buttons in the pause (Techniques): the focused one, or -1.</summary>
    private int _listRow = -1;
    /// <summary>The title has been left once on this machine (the first launch's line about flashing then goes: Q37).</summary>
    private bool _titleSeen;

    private const string TitleSeenKey = "title_seen";

    private bool TitleUp => _runMode && _onTitle;

    private const int TitleNewRun = 0, TitleQuit = 1;
    private const int PauseResume = 0, PauseTechniques = 1, PauseFlashing = 2, PauseAbandon = 3, PauseRows = 4;

    private void BuildMenuPage(CanvasLayer layer, Control playtest)
    {
        _playtest = playtest;
        _page = new MenuPage { Name = "Menus" };
        layer.AddChild(_page);
        _titleSeen = LoadFlag(TitleSeenKey);
    }

    // ------------------------------------------------------------------ input

    private static bool IsBack(InputEvent e, Command command, Slot? slot) =>
        slot == Slot.Circle || (command == Command.Menu && e is not InputEventJoypadButton);

    private static bool IsChoose(InputEvent e, Command command, Slot? slot) =>
        (slot != null && slot != Slot.Circle) || command == Command.Restart || (command == Command.Menu && e is InputEventJoypadButton);

    /// <summary>The title: ↑/↓ and choose. True: used.</summary>
    private bool TitleInput(InputEvent e, Command command, Slot? slot)
    {
        if (command == Command.MenuUp || command == Command.MenuDown) 
        {
            _titleRow = 1 - _titleRow;
            PlayUi(SoundSheet.UiMove);
        }
        else if (IsChoose(e, command, slot) || slot == Slot.Circle)
        {
            if (_titleRow == TitleQuit)
            {
                GetTree().Quit();
                return true;
            }
            PlayUi(SoundSheet.UiConfirm);
            LeaveTitle();
        }
        RefreshMenu();
        return true;
    }

    /// <summary>New Run: the title goes, the run's first screen comes, the music turns to the fights'.</summary>
    private void LeaveTitle()
    {
        _onTitle = false;
        _runRow = 0;
        _asking = false;
        _runNote = "";
        if (!_titleSeen)
        {
            _titleSeen = true;
            SaveFlag(TitleSeenKey, true);
        }
        PickMusic();
    }

    /// <summary>Back to the title (a run given up, or over): a new run waits, the opening theme plays.</summary>
    private void GoToTitle()
    {
        _menuOpen = false;
        _asking = false;
        _listRow = -1;
        _runFighting = false;
        if (_run.Phase != RunPhase.ChooseStarter || _run.Chamber != 0) _run.Restart();
        _runRow = 0;
        _runNote = "";
        _onTitle = true;
        _titleRow = TitleNewRun;
        NewDuel();
        RefreshDoors();
        PickMusic();
    }

    private void OpenPause()
    {
        _menuOpen = true;
        _pending = 0;
        _pauseRow = PauseResume;
        _listRow = -1;
        _asking = false;
    }

    /// <summary>The run's pause: the rows, browsing your buttons, abandoning with a confirm step.</summary>
    private bool PauseInput(InputEvent e, Command command, Slot? slot)
    {
        bool back = IsBack(e, command, slot) || command == Command.Menu, choose = IsChoose(e, command, slot) && command != Command.Menu;
        if (_asking)
        {
            if (command == Command.MenuLeft || command == Command.MenuRight) TurnAsk();
            else if (back) LeaveAsk();
            else if (choose)
            {
                if (_askBack) LeaveAsk();
                else
                {
                    PlayUi(SoundSheet.UiConfirm);
                    GoToTitle();
                    return true;
                }
            }
        }
        else if (_listRow >= 0)
        {
            int n = Slots.All.Length;
            if (command == Command.MenuUp) _listRow = (_listRow + n - 1) % n;
            else if (command == Command.MenuDown) _listRow = (_listRow + 1) % n;
            else if (back) _listRow = -1;
            if (command == Command.MenuUp || command == Command.MenuDown) PlayUi(SoundSheet.UiPage);
            else if (back) PlayUi(SoundSheet.UiBack);
        }
        else if (command == Command.MenuUp) MovePause(PauseRows - 1);
        else if (command == Command.MenuDown) MovePause(1);
        else if (back) Resume();
        else if (choose)
        {
            switch (_pauseRow)
            {
                case PauseResume: Resume(); break;
                case PauseTechniques:
                    _listRow = 0;
                    PlayUi(SoundSheet.UiPage);
                    break;
                case PauseFlashing:
                    ToggleReduceFlashing();
                    PlayUi(SoundSheet.UiConfirm);
                    break;
                case PauseAbandon: Ask(); break;
            }
        }
        RefreshMenu();
        return true;
    }

    private void MovePause(int by)
    {
        _pauseRow = (_pauseRow + by) % PauseRows;
        PlayUi(SoundSheet.UiMove);
    }

    private void Resume()
    {
        _menuOpen = false;
        PlayUi(SoundSheet.UiResume);
    }

    /// <summary>The confirm step comes up, on Confirm.</summary>
    private void Ask()
    {
        _asking = true;
        _askBack = false;
        PlayUi(SoundSheet.UiOpen);
    }

    /// <summary>The confirm step's focus goes to its other button.</summary>
    private void TurnAsk()
    {
        _askBack = !_askBack;
        PlayUi(SoundSheet.UiMove);
    }

    /// <summary>"No": back from the confirm step.</summary>
    private void LeaveAsk()
    {
        _asking = false;
        PlayUi(SoundSheet.UiBack);
    }

    /// <summary>A run screen (not the title, not the pause): rows, the confirm step, a button, or a press to go on.</summary>
    private bool ScreenInput(InputEvent e, Command command, Slot? slot)
    {
        bool choose = IsChoose(e, command, slot);
        switch (_run.Phase)
        {
            case RunPhase.PlaceMove:
                if (slot != null || command == Command.Restart) Confirm(slot);
                break;
            case RunPhase.ChooseStarter:
            case RunPhase.Reward:
                if (_asking)
                {
                    if (command == Command.MenuLeft || command == Command.MenuRight) TurnAsk();
                    else if (IsBack(e, command, slot) || choose && _askBack) LeaveAsk();
                    else if (choose)
                    {
                        _asking = false;
                        PlayUi(SoundSheet.UiConfirm);
                        Confirm(slot);
                    }
                    break;
                }
                int rows = RunRows();
                if (command == Command.MenuUp && rows > 0) _runRow = (_runRow + rows - 1) % rows;
                else if (command == Command.MenuDown && rows > 0) _runRow = (_runRow + 1) % rows;
                else if (choose && rows > 0) Ask();
                if ((command == Command.MenuUp || command == Command.MenuDown) && rows > 1) PlayUi(SoundSheet.UiMove);
                break;
            case RunPhase.Victory:
            case RunPhase.Defeat:
                if (choose || slot != null)
                {
                    PlayUi(SoundSheet.UiConfirm);
                    GoToTitle();
                }
                break;
            default:
                if (choose || slot != null)
                {
                    PlayUi(SoundSheet.UiConfirm);
                    Confirm(slot);
                }
                break;
        }
        RefreshMenu();
        return true;
    }

    // ------------------------------------------------------------------ the views

    /// <summary>Draws the run's menu page for what is up now (or hides it).</summary>
    private void ShowRunPage()
    {
        _page.Show(RunView());
        _playtest.Visible = !TitleUp;
    }

    private MenuView RunView()
    {
        var v = new MenuView { Glyphs = ShotGlyphs ?? _glyphs };
        if (!_runMode) return v;
        if (TitleUp) TitleView(v);
        else if (_menuOpen && (_runFighting || RunRoaming)) PauseView(v);
        else if (RunScreenUp)
        {
            switch (_run.Phase)
            {
                case RunPhase.ChooseStarter: StarterView(v); break;
                case RunPhase.PlaceMove: PlaceView(v); break;
                case RunPhase.Fight: CardView(v); break;
                case RunPhase.Reward: RewardView(v); break;
                case RunPhase.Victory:
                case RunPhase.Defeat: VerdictView(v); break;
            }
        }
        return v;
    }

    private static MenuPrompt Choose(string word) => new(Slot.Cross, "Enter", Words.Of(word));
    private static MenuPrompt Back(string word) => new(Slot.Circle, "Esc", Words.Of(word));

    private void TitleView(MenuView v)
    {
        v.Screen = MenuScreen.Title;
        v.Page = Brand.Theme.Ink;
        v.Rows.Add(new MenuRow { Text = Words.Of("word.new_run") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.quit") });
        v.Focus = _titleRow;
        if (!_titleSeen) v.Line = Words.Of("word.first_launch");
        v.Prompts.Add(Choose("word.select"));
    }

    private void PauseView(MenuView v)
    {
        v.Screen = MenuScreen.Pause;
        v.Page = Brand.Theme.Ink;
        v.Title = Words.Of("word.paused");
        // The chamber you are in; never how many there are (Chan, 2026-12-22). Chamber 0 has no number to give.
        int chamber = _runFighting && _run.Enemy != null ? _run.Enemy.Number : _run.Chamber;
        v.Kicker = chamber > 0 ? Words.Chamber(chamber) : "";
        v.Rows.Add(new MenuRow { Text = Words.Of("word.resume") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.techniques") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.reduce_flashing"), Right = Words.Of(ReduceFlashing ? "word.on" : "word.off") });
        v.Rows.Add(new MenuRow { Text = Words.Of("word.abandon_run") });
        v.Focus = _pauseRow;
        v.ListFocus = _listRow;
        FillPlaces(v);
        var you = _run.Player;
        var browsing = _listRow >= 0 ? you[Slots.All[_listRow]] : null;
        if (browsing != null)
        {
            v.CommandsOf = Words.Move(browsing);
            v.Commands.AddRange(CommandList.Of(you, Slots.All[_listRow]));
            v.NotesHeading = Words.Category(browsing.Category);
            var picks = you.PicksOf(browsing);
            if (picks.Count == 0) v.Notes.Add(Words.Of("word.no_levels"));
            foreach (var p in picks) v.Notes.Add($"{Words.Level(p.Level)} · {Words.Option(p.Option)}   {Words.OptionText(p)}");
        }
        else if (_listRow < 0)
        {
            v.NotesHeading = Words.Of("word.you");
            string Stat(string word, string value) => Words.Whole($"{Words.Of(word)} {value}");
            v.Notes.Add(string.Join("   ·   ", Stat("word.hp", $"{_run.Hp} / {_run.MaxHp}"), Stat("word.stamina", $"{_run.MaxStamina}"), Stat("word.qi", QiText.OutOf(_run.Qi, _run.MaxQi))));
            if (you.Knacks.Count > 0)
                v.Notes.Add(KnackList());
        }
        if (_asking)
        {
            v.Ask = Words.Of("word.abandon_this");
            v.AskLine = Words.Of("word.abandon_line");
            v.AskBack = _askBack;
        }
        v.Prompts.Add(Back("word.resume"));
        v.Prompts.Add(Choose("word.select"));
    }

    /// <summary>Your knacks on one line.</summary>
    private string KnackList() =>
        $"{Words.Of("word.knacks")}   {string.Join(Words.Chinese ? "、" : ", ", _run.Player.Knacks.Select(k => Words.Whole(Words.Knack(k))))}";

    /// <summary>Your eight buttons on the bagua (and the pause's list): each technique's seal, name and level.</summary>
    private void FillPlaces(MenuView v)
    {
        var you = _run.Player;
        foreach (var place in v.Places)
        {
            var t = you[place.Slot];
            place.Empty = t == null;
            if (t == null) continue;
            place.Mark = Words.Seal(t.Category);
            place.Name = Words.Move(t);
            place.Level = you.LevelOf(t);
        }
    }

    private void StarterView(MenuView v)
    {
        v.Screen = MenuScreen.Choose;
        v.Kicker = Words.Of("word.first_technique");
        v.Title = Words.Of("word.choose_one");
        foreach (var t in _run.Starters)
            v.Rows.Add(new MenuRow { Text = Words.Move(t), Icon = RowIcon.Seal, Mark = Words.Seal(t.Category) });
        v.Focus = _runRow;
        v.Detail = new MenuDetail { Body = Words.MoveText(_run.Starters[Mathf.Clamp(_runRow, 0, _run.Starters.Count - 1)]) };
        Ask(v);
        v.Prompts.Add(Choose("word.choose"));
    }

    /// <summary>The confirm step over the focused row (menus/08).</summary>
    private void Ask(MenuView v)
    {
        if (!_asking || v.Focus < 0 || v.Focus >= v.Rows.Count) return;
        var row = v.Rows[v.Focus];
        v.Ask = Words.Of("word.take_this");
        v.AskLine = row.Text;
        v.AskBack = _askBack;
    }

    private void PlaceView(MenuView v)
    {
        v.Screen = MenuScreen.Place;
        var t = _run.Pending!;
        v.Kicker = Words.Of("word.new_technique");
        v.NewMark = Words.Seal(t.Category);
        v.NewName = Words.Move(t);
        v.Title = Words.Of("word.choose_button");
        v.Line = _runNote;
        FillPlaces(v);
    }

    /// <summary>The chamber card before a fight: the chamber's name, one tip, the seal and 开战 (Chan, 2026-12-22).</summary>
    private void CardView(MenuView v)
    {
        v.Screen = MenuScreen.Card;
        v.Title = Words.Chamber(_run.Enemy!.Number);
        // One tip a card, the same one however often the card is drawn again.
        if (_tipFor != _run.Enemy)
        {
            _tipFor = _run.Enemy;
            _tip = _tips.Next();
        }
        v.Line = _tip;
        v.Prompts.Add(Choose("word.fight"));
    }

    private readonly Tips _tips = new(System.Environment.TickCount);
    private EnemyPlan? _tipFor;
    private string _tip = "";

    /// <summary>What winning behind a door gives, in the game's voice.</summary>
    private string DoorGives(Door d) => d.Kind switch
    {
        DoorKind.LearnMove => Words.Fill("gives.learn_move", Words.Move(d.Move!)),
        DoorKind.Medicine or DoorKind.Elixirs when _run.QiRoom <= 0 => Words.Of($"gives.{Words.DoorKey(d.Kind)}_no_qi"),
        _ => Words.Of("gives." + Words.DoorKey(d.Kind)),
    };

    private void RewardView(MenuView v)
    {
        v.Screen = MenuScreen.Choose;
        v.Kicker = Words.Door(_run.Door!.Kind);
        v.Title = Words.Of("word.choose_one");
        // The rows name the technique alone, so the level is up here.
        if (_run.Offers.Count > 0 && _run.Offers[0].Kind == OfferKind.Upgrade)
            v.Kicker += " · " + Words.Level(_run.Offers[0].Option!.Level);
        var details = new List<MenuDetail>();
        foreach (var o in _run.Offers)
        {
            var (row, detail) = OfferRow(o);
            v.Rows.Add(row);
            details.Add(detail);
        }
        v.Focus = _runRow;
        if (_runRow >= 0 && _runRow < details.Count) v.Detail = details[_runRow];
        Ask(v);
        v.Prompts.Add(Choose("word.choose"));
    }

    /// <summary>A reward as a row (its mark and name) and the box beside it (its description, or its gauges now and after).</summary>
    private (MenuRow row, MenuDetail detail) OfferRow(Offer o)
    {
        MenuRow Seal(Technique t) => new() { Icon = RowIcon.Seal, Mark = Words.Seal(t.Category), Text = Words.Move(t) };
        switch (o.Kind)
        {
            case OfferKind.Stats:
            {
                // One gauge per offer (Medicine); the Elixirs' offers raise two: the row names both and wears the first one's mark.
                var detail = new MenuDetail();
                var names = new List<string>();
                void Raise(RowIcon gauge, string word, int now, int by)
                {
                    if (by <= 0) return;
                    names.Add(Words.Of(word));
                    detail.Gauges.Add((gauge, now, now + by));
                }
                Raise(RowIcon.HpStroke, "word.max_hp", _run.MaxHp, o.Hp);
                Raise(RowIcon.StaminaStroke, "word.max_stamina", _run.MaxStamina, o.Stamina);
                Raise(RowIcon.QiBead, "word.max_qi", _run.MaxQi, o.Qi);
                return (new MenuRow { Icon = detail.Gauges.Count > 0 ? detail.Gauges[0].gauge : RowIcon.None, Text = string.Join(Words.Of("word.and"), names) }, detail);
            }
            case OfferKind.Upgrade:
                return (new MenuRow { Icon = RowIcon.Letter, Mark = Words.Option(o.Option!.Option), Text = Words.Move(o.Move!) },
                    new MenuDetail { Body = Words.OptionText(o.Option) });
            case OfferKind.PickMove:
                return (Seal(o.Move!), new MenuDetail { Body = Words.Fill("word.options_next", Words.Number(_run.Player.LevelOf(o.Move!) + 1)) });
            case OfferKind.NewMove:
                return (Seal(o.Move!), new MenuDetail { Body = Words.MoveText(o.Move!) });
            case OfferKind.ChooseUpgrade:
                return (new MenuRow { Icon = RowIcon.Letter, Mark = "升", Text = Words.Of("word.level_up") }, new MenuDetail { Body = Words.Of("word.level_choice") });
            case OfferKind.Knack:
                return (new MenuRow { Icon = RowIcon.Seal, Mark = Words.KnackSeal, Text = Words.Knack(o.Knack!) }, new MenuDetail { Body = Words.KnackText(o.Knack!) });
            default:
                return (new MenuRow { Text = o.Kind.ToString() }, new MenuDetail());
        }
    }

    private void VerdictView(MenuView v)
    {
        v.Screen = MenuScreen.Verdict;
        bool lost = _run.Phase == RunPhase.Defeat;
        v.Page = lost ? Brand.Theme.Ink : Brand.Theme.Paper;
        v.Title = Words.Of(lost ? "word.defeat" : "word.victory");
        v.Notes.Add(lost ? Words.Fill("word.fell_in", Words.Number(_run.Chamber)) : Words.Of("word.all_fall"));
        if (_run.Player.Knacks.Count > 0)
            v.Notes.Add(KnackList());
        FillPlaces(v);
        v.Prompts.Add(Choose("word.continue"));
    }

    // ------------------------------------------------------------------ the title's stage

    /// <summary>
    /// Each frame: on the title the hero stands alone on the Ink page (menus/01): the chamber, the floor and the opponent are
    /// hidden and the world's background is the Ink page's. Everything comes back as the title goes.
    /// </summary>
    private void TitleStage()
    {
        bool title = TitleUp;
        var back = title ? Brand.Paper.Ink : Brand.Paper.Paper;
        if (_world.BackgroundColor != back) _world.BackgroundColor = back;
        if (_room != null) _room.Visible = _roomOn && !title;
        if (_floor != null) _floor.Visible = !_roomOn && !title;
        if (title)
        {
            _opponent.Visible = false;
            _opponentShadow.Visible = false;
        }
        else if (!RunRoaming && !_opponent.Visible)
        {
            _opponent.Visible = true;
            _opponentShadow.Visible = true;
        }
    }

    /// <summary>The title's camera: in front of the hero, a little to their right, the whole figure in the middle of the screen.</summary>
    private static void TitleCamera(Vector3 me, Vector3 them, out Vector3 spot, out Vector3 look)
    {
        var front = (them - me) with { Y = 0 };
        if (front.LengthSquared() < 0.0001f) front = Vector3.Forward;
        look = me with { Y = 0.92f };
        spot = look + front.Normalized().Rotated(Vector3.Up, Mathf.DegToRad(-24f)) * 2.9f + Vector3.Up * 0.12f;
    }

    // ------------------------------------------------------------------ settings

    private static bool LoadFlag(string key)
    {
        var config = new ConfigFile();
        return config.Load(SettingsPath) == Error.Ok && (bool)config.GetValue(SettingsSection, key, false);
    }

    private static void SaveFlag(string key, bool on)
    {
        var config = new ConfigFile();
        config.Load(SettingsPath);
        config.SetValue(SettingsSection, key, on);
        config.Save(SettingsPath);
    }
}

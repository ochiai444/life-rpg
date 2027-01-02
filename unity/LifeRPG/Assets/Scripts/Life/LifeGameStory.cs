// 본편에 줄거리 붙이기 (LifeGame 의 한 부분): 지금 할 일 안내 · 갈 곳 표시 · 장면 시작과 끝 · 성과 민준의 자리.
// 진행과 저장은 Core 의 LifeSession(LifeStory.cs), 화면은 StoryView, 무대는 StoryStage.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LifeRpg.Core;
using UnityEngine;
using UnityEngine.UI;

public partial class LifeGame
{
    public StoryView Story { get; private set; }
    public StoryStage StorySet { get; private set; }
    /// <summary>줄거리 장면을 보는 중</summary>
    public bool StoryOpen => Story && Story.Open;

    const string CastleStory = "kinder-main";
    const float StoryReach = 1.9f, StoryAuto = 4.5f;

    Transform storyMarks;
    readonly List<Transform> marks = new();
    /// <summary>여러 개를 찾는 단계에서 이미 주운 것 (집에 다녀와도 다시 생기지 않게). 저장하지는 않는다: 다시 켜면 그 단계 처음부터</summary>
    readonly HashSet<string> taken = new();
    StoryStep takenFor;
    Vector3? friendHome;
    /// <summary>다가가면 저절로 시작하는 단계: Esc 로 그만둔 뒤에는 한 번 멀어져야 다시 시작한다</summary>
    bool autoArmed = true;

    void BuildStoryUi(Transform canvas)
    {
        StorySet = new GameObject("Story Stage").AddComponent<StoryStage>();
        StorySet.Home = homeOrigin;
        StorySet.Find = id => npcFigures.TryGetValue(Session.Data.Friends[Session.Stage.Key].Id == id ? "stage" : id, out var t) ? t : null;
        StorySet.TimeOfDay = slot => { storyLight = slot; SyncSlot(false); };
        Story = gameObject.AddComponent<StoryView>();
        Story.Build(canvas, StorySet);
    }

    // ---------------- 자리 ----------------
    /// <summary>성의 모습과 민준의 자리를 지금 진행에 맞춘다 (장소가 바뀔 때, 하루가 넘어갈 때, 단계가 끝날 때)</summary>
    void RefreshStory(bool moveFriend = true)
    {
        RefreshMain(moveFriend);
        PlaceQuests(moveFriend);
        HeroBand.Set(player.hero, Session.HasPlainBand);
    }

    void RefreshMain(bool moveFriend)
    {
        var s = Session;
        if (moveFriend) PlaceStory(s.ActiveStory is { Quest: true } ? null : s.ActiveStory, s.ActiveStory is { Quest: true } ? null : s.ActiveStep);
        // 유치원 말고 다른 시기의 자리 · 꾸밈 (LifeGameStoryPlaces.cs)
        var e = s.StoryById(CastleStory);
        bool here = e != null && s.Stage.Key == e.Stage;
        bool active = here && s.ActiveStory == e, seen = here && s.StorySeen(CastleStory);
        int step = s.Save.StoryStep;
        var c = StoryStage.Castle.None;
        if (active && step >= e.StepIndex("build"))
            c = step == e.StepIndex("build") ? StoryStage.Castle.Building : step <= e.StepIndex("fall") ? StoryStage.Castle.Standing : StoryStage.Castle.Rubble;
        else if (seen) c = s.Day > s.Save.StorySeen[CastleStory] ? StoryStage.Castle.Big : StoryStage.Castle.Rubble;
        StorySet.Show(c);

        if (s.Stage.Key != StageKey.Kinder) { BuildMarks(); SyncSlot(false); return; }
        // 민준은 이야기하는 동안 성 옆에 있다 (말 걸기 자리도 같이 옮긴다)
        if (moveFriend)
        {
            bool atCastle = c != StoryStage.Castle.None && (active || !s.StoryDone(CastleStory, "next"));
            PlaceFriend(atCastle ? StoryStage.MinjunPos : null);
            StorySet.Sad(active && step > e.StepIndex("fall"));
        }
        BuildMarks();
        SyncSlot(false);
    }

    void PlaceFriend(Vector3? at, Vector3? look = null)
    {
        var spot = InHome ? null : LifeSpot.All.FirstOrDefault(x => x.key == "friend" && x.npc == "stage" && x.world == "town");
        if (!spot) { StorySet.BeginScene(player, npcFigures.TryGetValue("stage", out var f) ? f : null); return; }
        friendHome ??= spot.transform.position;
        var pos = at ?? friendHome.Value;
        spot.transform.position = pos;
        if (!npcFigures.TryGetValue("stage", out var t) || !t) return;
        t.gameObject.SetActive(true);
        var to = look ?? (at != null ? StoryStage.Front : new Vector3(0, 0, -10));
        t.SetPositionAndRotation(pos, Quaternion.LookRotation(new Vector3(to.x - pos.x, 0, to.z - pos.z)));
        StorySet.BeginScene(player, t);
    }

    /// <summary>지금 할 일: 진행 중인 단계, 아니면 다음 날 장면</summary>
    StoryStep StoryNow => Session?.StoryNextDay()?.NextDay ?? Session?.ActiveStep;   // 메인을 하는 중에는 다음 날 장면이 나오지 않는다

    void BuildMarks()
    {
        if (!storyMarks) storyMarks = new GameObject("Story Marks").transform;
        UiKit.Clear(storyMarks);
        marks.Clear();
        var step = StoryNow;
        if (step == null) return;
        if (takenFor != step) { takenFor = step; taken.Clear(); }
        bool many = step.Do == "pickup" && !BehindDoor(step);
        int n = many ? step.Count : 1;
        for (int i = 0; i < n; i++)
        {
            if (many && taken.Contains(i.ToString())) continue;
            var m = Figure.Pickup(storyMarks, StoryPoint(step) + Vector3.right * (n > 1 ? (i - (n - 1) * 0.5f) * 2.4f : 0), true);
            m.name = i.ToString();
            marks.Add(m);
        }
    }

    Vector3 StoryPoint(StoryStep step) => HousePoint(step) ?? TownPoint(step);

    Vector3 TownPoint(StoryStep step)
    {
        if (StoryPlace(step) is { } at) return at;
        var spot = LifeSpot.All.FirstOrDefault(s => s.key == step.At.Spot && !s.IsSport && (s.key != "friend" || s.npc == (step.At.Npc ?? "stage")));
        if (!spot) return player.transform.position;
        // 말 걸기 자리는 사람 바로 앞, 게시판은 조금 옆 (게시판 보기와 겹치지 않게)
        return spot.transform.position + (spot.key == "friend" ? Vector3.back * 1.2f : new Vector3(-1.9f, 0, -0.9f));
    }

    int NearMark()
    {
        int best = -1;
        if (BehindDoor(StoryNow)) return best;   // 문부터 지나야 한다
        float bd = StoryReach;
        for (int i = 0; i < marks.Count; i++)
        {
            if (!marks[i]) continue;
            float d = Flat(marks[i].position - player.transform.position);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    /// <summary>E: 줄거리에 쓸 것이 앞에 있으면 그것부터</summary>
    bool StoryInteract()
    {
        var step = StoryNow;
        int i = step == null ? -1 : NearMark();
        if (i < 0) return false;
        // 평소 행동을 하는 단계: 아직 안 했으면 그 행동부터
        if (step.Do == "action" && !Session.StoryActed(step) && IsActionKey(step.At.Spot, out var act)) { DoAction(act); return true; }
        if (step.Do == "pickup")
        {
            taken.Add(marks[i].name);
            Destroy(marks[i].gameObject);
            marks.RemoveAt(i);
            Sfx.I?.Play("hit");
            if (marks.Count > 0) return true;   // 두 개를 찾아야 하면 하나 더
        }
        takenFor = null;   // 장면을 그만두면 이 단계 처음부터
        StartCoroutine(RunStory());
        return true;
    }

    string StoryPrompt() => StoryNow is { } step && NearMark() >= 0 ? step.Goal : null;

    string StartGoal(StoryEvent e) => e.StartRest ? "기숙사에서 쉬기" : $"{Session.StoryName(e.StartNpc)}에게 말 걸어 보기";

    void UpdateStory()
    {
        string goal = null, other = null;
        if (Session != null && State == Mode.Play)
        {
            if (Session.ResumeStory()) { Persist(); RefreshStory(); }   // 하루가 지나 기다리던 의뢰를 이어서 할 때가 됐다
            foreach (var m in marks) if (m) m.Rotate(0, 90 * Time.deltaTime, 0, Space.World);
            var step = StoryNow;
            if (step != null && marks.Count == 0) BuildMarks();   // 저녁이 지나 아침이 되면 다음 날 장면이 생긴다
            if (step == null && marks.Count > 0) BuildMarks();
            if (step != null && marks.Count > 0)
            {
                float d = marks.Where(m => m).Min(m => Flat(m.position - player.transform.position));
                goal = $"{step.Goal}   <color=#FFD23F>{Mathf.RoundToInt(d)} m</color>";
                if (d > StoryAuto + 1.5f) autoArmed = true;
                // 의뢰를 하는 중에도 메인은 열린다
                if (Session.ActiveStory is { Quest: true } && Session.StoryToStart() is { Quest: false } main) other = StartGoal(main);
                if (step.Do == "action" && Session.StoryActed(step) && autoArmed) { StartCoroutine(RunStory()); return; }
                if (step.Do == "goto" && !InHome && !BehindDoor(step) && autoArmed && d < StoryAuto) StartCoroutine(RunStory());
            }
            else if (Session.StoryToStart() is { } e) goal = StartGoal(e);
            string league = LeagueGoal();
            if (goal == null) goal = league;
            else if (other == null) other = league;   // 의뢰가 기다리거나 하는 중이어도 대회가 열렸다는 것은 보인다
        }
        SetGoal(goal, other);
    }

    // ---------------- 장면 ----------------
    void OpenStoryScreen()
    {
        State = Mode.Minigame;
        holdToasts = true;
        hudRoot.gameObject.SetActive(false);
        labelRoot.gameObject.SetActive(false);
        toastRoot.gameObject.SetActive(false);
        storyMarks.gameObject.SetActive(false);
        foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(false);   // 줍기가 장면을 가리지 않게
        Story.Show();
    }

    void CloseStoryScreen()
    {
        Story.Hide();
        StorySet.EndScene();
        hudRoot.gameObject.SetActive(true);
        labelRoot.gameObject.SetActive(true);
        toastRoot.gameObject.SetActive(true);
        storyMarks.gameObject.SetActive(true);
        foreach (var (_, t) in pickups) if (t) t.gameObject.SetActive(true);
        holdToasts = false;
        foreach (var t in heldToasts) Toast(t.icon, t.title, t.text, t.tone);
        heldToasts.Clear();
        State = Mode.Play;
    }

    /// <summary>친구에게 말을 걸어 이야기를 시작한다</summary>
    public void StartStory(StoryEvent e)
    {
        Session.StartStory(e);
        Persist();
        RefreshStory();
        StartCoroutine(RunStory());
    }

    /// <summary>지금 단계(와 바로 이어지는 단계들)를 보여 준다. 끝난 단계마다 저장하고, Esc 면 그 단계 처음으로 남는다</summary>
    IEnumerator RunStory()
    {
        if (State != Mode.Play) yield break;
        var next = Session.StoryNextDay();
        var story = Session.ActiveStory;
        List<StoryCard> hidden = null;
        double bonus = 0;   // 하트가 차면서 받은 코인
        var step = StoryNow;
        if (step == null) yield break;
        LeaveHouse();   // 장면은 모두 동네나 따로 만든 무대에서 나온다
        npcFigures.TryGetValue("stage", out var friend);
        OpenStoryScreen();
        StorySet.BeginScene(player, friend);
        bool first = true;
        StoryEvent finished = null;
        while (true)
        {
            StorySet.FillPower = 1;
            Stand(step, friend);
            StorySet.Fill(!InHome && (storyLight ?? Session.C.Turn % Rules.Slots.Length) == 2 ? 1 : 0);
            if (Session.Stage.Key == StageKey.Kinder && step.Rewind != StorySet.InRewind) StorySet.Rewind(step.Rewind);
            if (step.Do == "touchBand") yield return Story.Press(step.Goal, step.Prop);
            if (step.Do == "give") yield return Story.Press(step.Goal, step.Prop == "bread" ? "buns" : step.Prop, "건네기");
            if (!Story.Aborted) yield return Story.Play(step.Beats, Session, step.Do == "minigame" ? done => StoryMinigame(step, done) : null);
            if (Story.Aborted) break;
            first = false;
            if (next != null) { Session.FinishNextDay(next); Persist(); break; }
            double coins = Session.Save.Coins;
            finished = Session.AdvanceStory();
            if (finished != null) bonus = Session.Save.Coins - coins - finished.Coins - Session.StoryHeartStories.Sum(st => st.Coins);
            if (finished != null && Session.StoryHeartStories.Count > 0)
            {
                var who = Session.Npc(finished.HeartsNpc);
                hidden = Session.StoryHeartStories.Select(st => new StoryCard { Emblem = who.Face, Title = $"{who.Name}: {st.Title}", Text = $"{st.Text}\n\n🪙 +{st.Coins} 코인 · 📖 이야기 수집", Tone = "mint", Confetti = true }).ToList();
            }
            Persist();
            var prev = step;
            step = Session.ActiveStep;
            if (finished != null || step == null || Session.ActiveStory != story || !step.ChainsAfter(prev)) break;
        }
        // 사람과 꾸밈의 자리가 바뀌는 순간은 잠깐 어둠으로 가린다
        if (!Story.Aborted && next == null && !InHome && Session.Stage.Key != StageKey.Kinder) { Story.Dark(1, 0.35f); yield return new WaitForSeconds(0.4f); }
        autoArmed = !Story.Aborted;
        bool stay = next != null && !first && Session.ActiveStory is not { Quest: true };   // 다음 날 장면이 막 끝났으면 민준은 그대로 성 옆에
        CloseStoryScreen();
        RefreshStory(!stay);
        // 장면에서 뛰어간 자리에 남았으면 말 걸기 자리도 거기로
        if (stay && !InHome && friend && LifeSpot.All.FirstOrDefault(x => x.key == "friend" && x.npc == "stage") is { } talkSpot) talkSpot.transform.position = friend.position;
        if (finished != null) Toast("📖", $"「{finished.Title}」", finished.Coins > 0 ? $"일기에 남겼어요 · 🪙 +{finished.Coins}" : "일기에 남겼어요", "pink");
        if (finished != null && finished.HeartsAdd > 0) Toast("❤", Session.Npc(finished.HeartsNpc).Name, $"하트 +{finished.HeartsAdd}" + (bonus > 0 ? $" · 🪙 +{bonus}" : ""), "pink");
        RefreshHud();
        if (hidden != null) ShowCards(hidden, null);
        if (finished != null && finished.Overnight) Night();   // 긴 저녁이 끝나고 다음 날 아침
    }

    /// <summary>장면이 시작될 때 주인공이 설 자리와 카메라</summary>
    void Stand(StoryStep step, Transform friend)
    {
        if (StandStory(step, friend)) return;
        if (step.At.District == "school")
        {
            var look = StoryStage.CastlePos - StoryStage.Front;
            if (step.Id == "fall") player.Teleport(StoryStage.Front + new Vector3(-3.6f, 0, -3.2f));   // 깃발을 들고 뛰어오는 자리
            else if (Flat(player.transform.position - StoryStage.Front) > 0.4f) player.Teleport(StoryStage.Front);
            look.y = 0;
            player.transform.rotation = Quaternion.LookRotation(look);
            StorySet.FrameCastle();
            return;
        }
        if (step.At.Npc != null && npcFigures.TryGetValue(step.At.Npc, out var resident) && resident) friend = resident;
        if (step.At.Spot == "friend" && friend) FaceFriend(friend);
        else StorySet.FramePeople(player.transform, null);
    }

    void FaceFriend(Transform friend)
    {
        var away = player.transform.position - friend.position;
        away.y = 0;
        away = away.sqrMagnitude < 0.01f ? Vector3.back : away.normalized;
        player.Teleport(friend.position + away * 1.45f + Vector3.up * 0.05f);
        player.transform.rotation = Quaternion.LookRotation(-away);
        friend.rotation = Quaternion.LookRotation(away);
        StorySet.FramePeople(player.transform, friend);
    }

    /// <summary>이벤트 안의 미니게임: 등급은 대사에만 쓰이고 경험치 · 피로 · 시간은 그대로</summary>
    IEnumerator StoryMinigame(StoryStep step, Action<Grade> done)
    {
        bool over = false;
        var game = Activities.GameFor(step.Activity, JsRandom.FromSystem(new System.Random()), Session.Data);
        if (game is FreeThrowGame ft && FreeThrow)
        {
            // 농구는 골대 앞에서 직접 던진다. 자기 카메라를 쓰므로 장면 카메라를 치웠다가 끝나면 다시 잡는다
            StorySet.DropCam();
            StorySet.DrillCoachAt(StoryStage.DrillCoach + new Vector3(2.2f, 0, 3.6f), StoryStage.DrillCoach + new Vector3(4, 0, 0));
            FreeThrow.Begin(ft, player, step.Goal, Activities.HelpText[step.Activity], g => { done(g); over = true; });
            while (!over) yield return null;
            npcFigures.TryGetValue("stage", out var friend);
            Stand(step, friend);
            yield break;
        }
        if (game is SportGame sport && SportFor(step.Activity) is { } field)
        {
            StorySet.DropCam();
            field.Begin(sport, player, step.Goal, Activities.HelpText[step.Activity], g => { done(g); over = true; });
            while (!over) yield return null;
            npcFigures.TryGetValue("stage", out var mate);
            Stand(step, mate);
            yield break;
        }
        if (ActionView.Can(step.Activity) && Acting)
        {
            StorySet.DropCam();
            Acting.Begin(step.Activity, game, player, step.Goal, Activities.HelpText[step.Activity], g => { done(g); over = true; });
            while (!over) yield return null;
            npcFigures.TryGetValue("stage", out var partner);
            Stand(step, partner);
            yield break;
        }
        Minigame.Begin(step.Activity, game, step.Goal, Activities.HelpText[step.Activity], g => { done(g); over = true; });
        while (!over) yield return null;
        if (Session.Stage.Key == StageKey.Kinder) StorySet.Show(StoryStage.Castle.Standing);
    }

    /// <summary>시기가 끝날 때의 장면 (저녁 광장). 성장 카드보다 먼저 나온다</summary>
    void PlayStageEnd(StoryEvent e, Action then)
    {
        npcFigures.TryGetValue("stage", out var friend);
        StartCoroutine(Fade(() =>
        {
            LeaveHouse();
            StorySet.Show(StoryStage.Castle.None);
            StorySet.Sad(false);
            storyLight = null;
            StorySet.Dress("");
            StorySet.DismissAll();
            PlaceFriend(null);
            BuildMarks();
            if (dayCycle) dayCycle.Go(2);
            shownSlot = -1;
            if (friend) FaceFriend(friend);
        }, "", () => StartCoroutine(Run())));

        IEnumerator Run()
        {
            OpenStoryScreen();
            StorySet.BeginScene(player, friend);
            if (friend) FaceFriend(friend);
            StorySet.Fill(1);
            yield return Story.Play(e.EndBeats, Session);
            CloseStoryScreen();
            then();
        }
    }

    /// <summary>놓친 소리를 주민이 들려주는 짧은 장면 (대학생)</summary>
    void PlayCatchUp(StoryEvent e, string npc)
    {
        StartCoroutine(Run());

        IEnumerator Run()
        {
            npcFigures.TryGetValue(npc, out var who);
            OpenStoryScreen();
            StorySet.BeginScene(player, who);
            if (who) FaceFriend(who);
            yield return Story.Play(e.CatchBeats, Session);
            bool done = !Story.Aborted;
            if (done) { Session.FinishCatchUp(e); Persist(); }
            CloseStoryScreen();
            if (done) Toast("📖", "일기장의 소리 빈칸을 채웠어요", "", "pink");
        }
    }
}

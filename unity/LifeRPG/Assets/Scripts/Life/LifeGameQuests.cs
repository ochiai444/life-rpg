// 의뢰의 자리 (LifeGame 의 한 부분): 의뢰 단계를 하러 갈 곳, 걸어 다닐 때 같이 다니는 사람, 끝낸 의뢰가 남긴 것.
// 장면 안의 자리와 카메라는 StoryStage 의 ...Quests.cs 에 있다.
using System.Linq;
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    /// <summary>이 단계가 하는 중인 의뢰의 것이면 그 의뢰 (메인이나 다음 날 장면이면 null)</summary>
    StoryEvent QuestOf(StoryStep step) => step != null && Session.ActiveStory is { Quest: true } q && Session.ActiveStep == step ? q : null;

    /// <summary>의뢰 단계의 표시 자리 (사람이나 행동 자리에서 하는 단계는 null: 그 자리를 그대로 쓴다)</summary>
    Vector3? QuestPlace(StoryStep step) => step.At.Near switch
    {
        "door-wall" => StorySet.Home + StoryStage.HeightWall + new Vector3(0, 0, -1.3f),
        "bakery-door" => StoryStage.Bakery + new Vector3(-1.2f, 0, -2.4f),
        "playground" => StoryStage.Playground + new Vector3(-1.6f, 0, -1.4f),
        // 공부 자리가 학교 앞과 도서관 두 곳이라 어느 쪽인지 정해 준다
        null when step.At.District == "school" && step.At.Spot == "intel" => StoryStage.FenceSpot + new Vector3(0, 0, -1.3f),
        "library-desk" => StoryStage.LibraryDesk + new Vector3(-0.6f, 0, -0.7f),
        "storage" => StoryStage.Storage + new Vector3(-0.3f, 0, -0.5f),
        "alley" => StoryStage.Shutter + new Vector3(-0.3f, 0, -2.0f),
        "court-bench" => StoryStage.CourtBench + new Vector3(-0.6f, 0, -1.6f),
        null when step.Do == "action" => LifeSpot.All.FirstOrDefault(s => s.key == step.At.Spot) is { } spot && spot ? spot.transform.position : null,
        "pond" => StoryStage.Pond + new Vector3(0.6f, 0, 0.9f),
        _ => null,
    };

    /// <summary>평소 행동(쉬기)을 해야 하는 의뢰 단계: 그 행동을 막 끝낸 단계의 id. 행동은 그대로 하고, 끝난 뒤에 장면이 이어진다</summary>
    string actionDone;

    bool ActionStep(ActionKey key) => StoryNow is { Do: "action" } step && IsActionKey(step.At.Spot, out var k) && k == key;

    /// <summary>행동을 끝냈을 때 (LifeGame.Finish). 장면은 결과 · 카드 · 다음 날 아침이 다 지나간 뒤 UpdateStory 가 연다</summary>
    void StoryActionDone(ActionKey key)
    {
        if (!ActionStep(key)) return;
        actionDone = StoryNow.Id;
        autoArmed = true;
    }

    /// <summary>의뢰 장면의 자리를 잡았으면 true</summary>
    bool StandQuest(StoryStep step, Transform friend)
    {
        if (QuestOf(step) is not { } q) return false;
        if (InHome) return StorySet.StandHomeQuest(q.Id, step.Id, player, friend);
        if (step.Rewind && q.Stage is StageKey.Kinder or StageKey.Elementary) SceneLight(2);
        return q.Stage switch
        {
            StageKey.Kinder => StorySet.StandKinderQuest(q.Id, step.Id, player),
            StageKey.Elementary => StorySet.StandElementaryQuest(q.Id, step.Id, player),
            StageKey.Middle => StorySet.StandMiddleQuest(q.Id, step.Id, player),
            StageKey.High => StorySet.StandHighQuest(q.Id, step.Id, player),
            StageKey.University => StandUniversityQuest(q.Id, step.Id),
            _ => false,
        };
    }

    bool StandUniversityQuest(string story, string step)
    {
        if (story == "university-q2" && step is "table" or "last") SceneLight(2);
        return StorySet.StandUniversityQuest(story, step, player);
    }

    /// <summary>걸어 다닐 때: 끝낸 의뢰가 남긴 것, 같이 다니는 친구의 자리</summary>
    void PlaceQuests(bool moveFriend)
    {
        StorySet.HeightLine(InHome && Session.Save.StorySets.Contains("height-line"));
        StorySet.WindowUmbrella(!InHome && Session.Save.StorySets.Contains("sound-pang"));
        var q = QuestOf(StoryNow);   // 메인의 다음 날 장면이 남아 있으면 그것부터: 친구는 아직 의뢰 자리로 가지 않는다
        string near = InHome || q == null ? null : Session.ActiveStep.At.Near;
        StorySet.QuestSet(near == "alley" && q.Id == "university-q1" && Session.ActiveStep.Id != "key" ? "alley-open" : near is "storage" or "alley" ? near
            : !InHome && Session.Save.StorySets.Contains("grandpa-tape") ? "alley-open" : "");
        if (q?.Id == "university-q2" && Session.ActiveStep.Id == "last") { storyLight = 2; SyncSlot(false); }   // 네 사람이 모인 저녁이 이어진다
        if (!moveFriend || q == null) return;
        switch (q.Id, Session.ActiveStep.Id)
        {
            case ("kinder-q2", "slide" or "share"): PlaceFriend(StoryStage.Playground + new Vector3(0.6f, 0, -0.6f), StoryStage.Playground + new Vector3(-3, 0, -4)); break;
            case ("middle-q2", "storage"): PlaceFriend(StoryStage.Storage + new Vector3(1.3f, 0, -0.4f), StoryStage.Storage + new Vector3(0, 0, -3)); break;
            case ("university-q1", not "chest"): PlaceFriend(StoryStage.Shutter + new Vector3(0.9f, 0, -2.0f), StoryStage.Shutter + new Vector3(0, 0, -6)); break;
            case ("middle-q2", "alley"): PlaceFriend(StoryStage.Shutter + new Vector3(1.0f, 0, -1.7f), StoryStage.Shutter + new Vector3(0, 0, -6)); break;
            case ("middle-q2", "tape"): PlaceFriend(StoryStage.MusicFront + new Vector3(1.6f, 0, -0.3f), StoryStage.MusicFront + new Vector3(0, 0, -4)); break;
            case ("high-q1", "bench" or "sweep" or "half"): PlaceFriend(StoryStage.CourtBench + new Vector3(1.0f, 0, -0.9f), StoryStage.CourtBench + new Vector3(0, 0, -5)); break;
            case ("kinder-q2", "pond"): PlaceFriend(StoryStage.Pond + new Vector3(1.9f, 0, 0.5f), StoryStage.Pond); break;
        }
    }
}

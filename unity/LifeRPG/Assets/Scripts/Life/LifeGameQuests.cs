// 의뢰의 자리 (LifeGame 의 한 부분): 의뢰 단계를 하러 갈 곳, 걸어 다닐 때 같이 다니는 사람, 끝낸 의뢰가 남긴 것.
// 장면 안의 자리와 카메라는 StoryStage 의 ...Quests.cs 에 있다.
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
        "pond" => StoryStage.Pond + new Vector3(0.6f, 0, 0.9f),
        _ => null,
    };

    /// <summary>의뢰 장면의 자리를 잡았으면 true</summary>
    bool StandQuest(StoryStep step, Transform friend)
    {
        if (QuestOf(step) is not { } q) return false;
        if (InHome) return StorySet.StandHomeQuest(q.Id, step.Id, player, friend);
        if (step.Rewind) SceneLight(2);
        return q.Stage switch
        {
            StageKey.Kinder => StorySet.StandKinderQuest(q.Id, step.Id, player),
            StageKey.Elementary => StorySet.StandElementaryQuest(q.Id, step.Id, player),
            _ => false,
        };
    }

    /// <summary>걸어 다닐 때: 끝낸 의뢰가 남긴 것, 같이 다니는 친구의 자리</summary>
    void PlaceQuests(bool moveFriend)
    {
        StorySet.HeightLine(InHome && Session.Save.StorySets.Contains("height-line"));
        StorySet.WindowUmbrella(!InHome && Session.Save.StorySets.Contains("sound-pang"));
        if (!moveFriend || QuestOf(Session.ActiveStep) is not { } q) return;
        switch (q.Id, Session.ActiveStep.Id)
        {
            case ("kinder-q2", "slide" or "share"): PlaceFriend(StoryStage.Playground + new Vector3(0.6f, 0, -0.6f), StoryStage.Playground + new Vector3(-3, 0, -4)); break;
            case ("kinder-q2", "pond"): PlaceFriend(StoryStage.Pond + new Vector3(1.9f, 0, 0.5f), StoryStage.Pond); break;
        }
    }
}

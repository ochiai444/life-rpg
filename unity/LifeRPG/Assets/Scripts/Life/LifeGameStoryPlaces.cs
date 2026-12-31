// 이야기마다 다른 자리 (LifeGame 의 한 부분): 단계에 따라 누가 어디에 있고, 무엇이 놓여 있고, 어떤 빛인지.
//   PlaceStory  걸어 다닐 때의 모습 (장면이 끝날 때 · 장소가 바뀔 때 · 하루가 넘어갈 때 부른다)
//   StoryPlace  그 단계를 하러 갈 곳
//   StandStory  장면이 시작될 때 주인공이 설 자리와 카메라
// 유치원 「무너진 블록 성」은 LifeGameStory.cs 에 있다.
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    /// <summary>이야기가 정한 빛 (0 아침 1 오후 2 저녁). null 이면 지금 시간 그대로</summary>
    int? storyLight;

    void PlaceStory(StoryEvent e, StoryStep step)
    {
        storyLight = null;
        if (Session.Stage.Key == StageKey.Baby) { StorySet.Dress(""); StorySet.DismissAll(); PlaceFriend(null); }
    }

    Vector3? StoryPlace(StoryStep step)
    {
        if (step.At.District == "school" && Session.Stage.Key == StageKey.Kinder) return StoryStage.Front;
        return null;
    }

    /// <summary>자리를 잡았으면 true, 아니면 보통 방식(마주 서기)으로</summary>
    bool StandStory(StoryStep step, Transform friend)
    {
        if (step.Memory) { StorySet.EnterMemory(step.Id); return true; }
        if (InHome) { StorySet.FrameHome(player, friend); return true; }
        return false;
    }
}

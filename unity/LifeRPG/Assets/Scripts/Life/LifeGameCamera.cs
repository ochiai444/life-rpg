// 본편에 카메라 붙이기 (LifeGame 의 한 부분): 저장된 시점 불러오기 · 바뀌면 저장 · 메뉴의 마우스 설정.
using System.Collections;
using LifeRpg.Core;
using UnityEngine;

public partial class LifeGame
{
    Coroutine zoomSave;

    void BindCamera()
    {
        lifeCam.InputGate = () => State == Mode.Play;
        lifeCam.Changed = view =>
        {
            if (view) { Persist(); return; }
            // 휠은 굴리는 동안 계속 바뀐다: 멈춘 뒤 한 번만 저장
            if (zoomSave != null) StopCoroutine(zoomSave);
            zoomSave = StartCoroutine(SaveZoom());
        };
    }

    void ApplyCameraPrefs() => lifeCam.Use(Session.Save.Camera);

    IEnumerator SaveZoom()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        zoomSave = null;
        Persist();
    }

    void CameraRows()
    {
        var p = Session?.Save.Camera;
        if (p == null) return;
        void Step(int dir) { p.StepSensitivity(dir); Persist(); Redraw(); }
        Row($"마우스 감도   {p.Sensitivity:0.0}", 70, null,
            ("느리게", () => Step(-1), p.Sensitivity > CameraPrefs.MinSensitivity), ("빠르게", () => Step(1), p.Sensitivity < CameraPrefs.MaxSensitivity));
        Row($"시점 위아래 반전   {(p.InvertY ? "켜짐" : "꺼짐")}", 70, null,
            (p.InvertY ? "끄기" : "켜기", () => { p.InvertY = !p.InvertY; Persist(); Redraw(); }, true));
    }
}

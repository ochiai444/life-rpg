// 본편 카메라 설정: 고른 시점 · 휠 거리 · 마우스 감도 · 위아래 반전. SaveData 의 settings.camera 에 저장한다.
using System;
using System.Collections.Generic;

namespace LifeRpg.Core
{
    /// <summary>V 를 누를 때마다 이 순서로 바뀐다</summary>
    public enum CameraView { Near, Far, First, Second }

    public sealed class CameraPrefs
    {
        public static readonly string[] Ids = { "near", "far", "first", "second" };
        public static readonly string[] Names = { "3인칭 가까이", "3인칭 멀리", "1인칭", "2인칭" };
        public const double MinSensitivity = 0.2, MaxSensitivity = 3, SensitivityStep = 0.2;
        const double MinZoom = 0.3, MaxZoom = 3;

        public CameraView View = CameraView.Near;
        /// <summary>휠로 맞춘 거리 (기본 거리의 배수)</summary>
        public double ZoomNear = 1, ZoomFar = 1;
        public double Sensitivity = 1;
        public bool InvertY;

        public static CameraView Next(CameraView v) => (CameraView)(((int)v + 1) % Ids.Length);

        /// <summary>감도를 dir 칸만큼 바꾼다 (소수점이 쌓이지 않게 반올림)</summary>
        public void StepSensitivity(int dir) =>
            Sensitivity = Math.Round(Clamp(Sensitivity + dir * SensitivityStep, MinSensitivity, MaxSensitivity), 2);

        public CameraPrefs Copy() => (CameraPrefs)MemberwiseClone();

        public Dictionary<string, object> ToObject() => new()
        {
            ["view"] = Ids[(int)View], ["zoomNear"] = ZoomNear, ["zoomFar"] = ZoomFar, ["sensitivity"] = Sensitivity, ["invertY"] = InvertY,
        };

        /// <summary>없거나 이상한 값은 기본값으로 (예전 저장 · 웹판 저장에는 아예 없다)</summary>
        public static CameraPrefs Read(object o)
        {
            int view = Array.IndexOf(Ids, J.Str(o, "view"));
            return new CameraPrefs
            {
                View = view < 0 ? CameraView.Near : (CameraView)view,
                ZoomNear = Num(o, "zoomNear", MinZoom, MaxZoom),
                ZoomFar = Num(o, "zoomFar", MinZoom, MaxZoom),
                Sensitivity = Num(o, "sensitivity", MinSensitivity, MaxSensitivity),
                InvertY = J.Bool(o, "invertY"),
            };
        }

        static double Num(object o, string key, double lo, double hi)
        {
            double v = J.Num(o, key, 1);
            return J.IsFinite(v) ? Clamp(v, lo, hi) : 1;
        }

        static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
    }
}

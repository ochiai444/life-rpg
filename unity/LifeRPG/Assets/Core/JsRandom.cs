// 웹판(JavaScript)과 비트 단위로 같은 난수와 반올림.
// 같은 시드면 웹과 같은 날씨·퀘스트·미니게임이 나온다.
using System;

namespace LifeRpg.Core
{
    /// <summary>0 이상 1 미만의 수를 돌려주는 난수 (JS 의 () => number)</summary>
    public delegate double Rng();

    public static class JsRandom
    {
        /// <summary>웹판 seeded() 와 같은 mulberry32</summary>
        public static Rng Seeded(uint seed)
        {
            uint a = seed;
            return () =>
            {
                unchecked
                {
                    a += 0x6D2B79F5u;
                    uint t = a;
                    t = (t ^ (t >> 15)) * (t | 1u);
                    t ^= t + (t ^ (t >> 7)) * (t | 61u);
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            };
        }

        /// <summary>웹판 hashString() 과 같은 FNV-1a (UTF-16 코드 단위 기준)</summary>
        public static uint HashString(string s)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in s) h = (h ^ c) * 16777619u;
                return h;
            }
        }

        /// <summary>시드 문자열에서 바로 난수 만들기: Seeded(HashString(s))</summary>
        public static Rng FromString(string s) => Seeded(HashString(s));

        /// <summary>시드 없는 난수 (Math.random 대신)</summary>
        public static Rng FromSystem(Random r = null)
        {
            r ??= new Random();
            return () => r.NextDouble();
        }

        /// <summary>웹판 Math.random().toString(36).slice(2, 10) 처럼 생긴 8글자 시드</summary>
        public static string NewSeed(Random r = null)
        {
            r ??= new Random();
            const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
            var chars = new char[8];
            for (int i = 0; i < chars.Length; i++) chars[i] = digits[r.Next(digits.Length)];
            return new string(chars);
        }
    }

    public static class JsMath
    {
        /// <summary>
        /// JS Math.round: .5 는 항상 위로 (2.5 → 3, -2.5 → -2).
        /// C# Math.Round 와 Mathf.RoundToInt 는 짝수 쪽으로 반올림해서 4.5 → 4 가 되므로 쓰지 않는다.
        /// </summary>
        public static double Round(double x) => Math.Floor(x + 0.5);

        public static int RoundToInt(double x) => (int)Math.Floor(x + 0.5);
    }
}

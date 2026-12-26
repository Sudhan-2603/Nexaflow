using UnityEngine;

namespace OilTankerDelivery
{
    /// <summary>
    /// Reusable UI text & card animation helpers: typewriter reveal, subtle frosted shimmer bar,
    /// and pulsing glow accents for NexaFlow's Digital Twin panels.
    /// </summary>
    public static class UIAnimations
    {
        public static string Typewriter(string fullText, float elapsedSeconds, float charsPerSec = 68f)
        {
            if (string.IsNullOrEmpty(fullText)) return "";
            int count = Mathf.Clamp(Mathf.FloorToInt(elapsedSeconds * charsPerSec), 0, fullText.Length);
            return fullText.Substring(0, count);
        }

        public static void DrawAnimatedShimmerBar(Rect barRect, Texture2D baseTex, Texture2D glowTex, float speed = 0.65f)
        {
            GUI.DrawTexture(barRect, baseTex);
            float t = Mathf.Repeat(Time.unscaledTime * speed, 1.4f) - 0.2f;
            float gx = barRect.x + barRect.width * t;
            float gw = barRect.width * 0.22f;
            float x0 = Mathf.Max(barRect.x, gx);
            float x1 = Mathf.Min(barRect.xMax, gx + gw);
            if (x1 > x0)
            {
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.85f);
                GUI.DrawTexture(new Rect(x0, barRect.y, x1 - x0, barRect.height), glowTex);
                GUI.color = prev;
            }
        }

        public static Color PulseColor(Color a, Color b, float speed = 3.2f)
        {
            return Color.Lerp(a, b, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed));
        }
    }
}

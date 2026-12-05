using System.Text;
using UnityEngine;

namespace SantaHeist
{
    /// Prototypowy HUD na OnGUI (bez assetów). Do podmiany na prawdziwe UI później.
    public class Hud : MonoBehaviour
    {
        GUIStyle title, big, mid, text, small, centerMid, centerText, prompt;
        float builtForHeight;

        static readonly Color Panel = new Color(0f, 0f, 0f, 0.72f);
        static readonly Color Gold = new Color(1f, 0.84f, 0.3f);

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            BuildStyles();

            switch (gm.State)
            {
                case GameState.Cutscene:
                    DrawCutscene(gm);
                    break;
                case GameState.Title:
                    DrawTitle();
                    break;
                case GameState.Intro:
                    DrawIntro(gm);
                    break;
                case GameState.Playing:
                    DrawPlaying(gm);
                    if (gm.Paused) DrawCenterPanel("PAUZA", "Esc – wróć do gry\nR – zacznij od nowa", 0.4f);
                    break;
                case GameState.HouseDone:
                    DrawHouseDone(gm);
                    break;
                case GameState.GameOver:
                    DrawCenterPanel("<color=#ff5050>PRZEGRANA</color>",
                        $"{gm.EndReason}\n\nWynik: <b>{gm.TotalScore}</b> pkt\n\nR lub Enter – od nowa", 0.5f);
                    break;
                case GameState.Victory:
                    DrawCenterPanel("<color=#ffd54a>ŚWIĘTA URATOWANE… PRAWIE</color>",
                        $"Wszystkie {gm.HouseCount} domy obrobione!\n\nWynik końcowy: <b>{gm.TotalScore}</b> pkt\n\nR lub Enter – jeszcze raz",
                        0.5f);
                    break;
            }
        }

        // ------------------------------------------------------------------ ekrany

        void DrawCutscene(GameManager gm)
        {
            var c = gm.Cutscene;
            if (c == null) return;
            float w = Screen.width, h = Screen.height, s = h / 1080f;
            float barH = h * 0.11f;

            // Filmowe pasy (letterbox)
            Fill(new Rect(0, 0, w, barH), Color.black);
            Fill(new Rect(0, h - barH, w, barH), Color.black);

            // Napisy
            if (!string.IsNullOrEmpty(c.Subtitle))
                GUI.Label(new Rect(w * 0.08f, h - barH + 18f * s, w * 0.84f, barH - 24f * s), c.Subtitle, centerMid);

            // Podpowiedź pominięcia
            GUI.Label(new Rect(0, 16f * s, w - 24f * s, 36f * s), "Spacja / Enter / Esc – pomiń", small);

            // Płynne pojawienie / wygaszenie
            if (c.FadeAlpha > 0.005f)
                Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, c.FadeAlpha));
        }

        void DrawTitle()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0.05f, 0.6f));
            float w = Screen.width, h = Screen.height;
            GUI.Label(new Rect(0, h * 0.18f, w, h * 0.12f), "<color=#ff5050>MIKOŁAJ</color>-ZŁODZIEJ", title);
            GUI.Label(new Rect(w * 0.2f, h * 0.34f, w * 0.6f, h * 0.4f),
                "Wejdź kominem, ukradnij wszystko z listy i ucieknij, zanim skończy się czas.\n" +
                "W kolejnym domu najpierw zostaw pod choinką to, co ukradłeś poprzednio.\n\n" +
                "Domownicy śpią – nie budź ich. Hałas (bieg, skrzypiące deski, wazony, zabawki)\n" +
                "i alarmy (kamery, lasery) ich budzą. Jeśli cię zobaczą – uciekaj albo się schowaj.\n\n" +
                "<b>WASD</b> ruch   <b>Mysz</b> rozglądanie   <b>Shift</b> bieg (głośno)\n" +
                "<b>C / Ctrl</b> kucanie (cicho, pod laserami)   <b>E</b> akcja   <b>Esc</b> pauza",
                centerText);
            GUI.Label(new Rect(0, h * 0.78f, w, h * 0.06f), "<color=#ffd54a>Enter – zacznij</color>", centerMid);
        }

        void DrawIntro(GameManager gm)
        {
            var house = gm.House;
            var sb = new StringBuilder();
            sb.AppendLine($"<b>{house.houseName}</b>   ({Difficulty(house.difficulty)})\n");
            sb.AppendLine("Do ukradzenia:");
            foreach (var id in house.shoppingList) sb.AppendLine($"   • {ItemCatalog.NameOf(id)}");
            sb.AppendLine($"\nCzas: <b>{FormatTime(house.timeLimit)}</b>");
            if (!gm.Delivered)
                sb.AppendLine($"\n<color=#ffd54a>Najpierw zostaw pod choinką prezenty z poprzedniego domu ({gm.ToDeliver.Count}).\nDopiero wtedy komin cię wypuści.</color>");
            sb.Append($"\n<color=#aaaaaa>Start za {Mathf.CeilToInt(gm.IntroLeft)}…  (Enter – od razu)</color>");
            DrawCenterPanel($"DOM {gm.HouseIndex + 1} / {gm.HouseCount}", sb.ToString(), 0.6f);
        }

        void DrawHouseDone(GameManager gm)
        {
            var sb = new StringBuilder();
            foreach (var line in gm.Breakdown) sb.AppendLine(line);
            sb.AppendLine($"\nWynik domu: <b>{gm.LastHouseScore}</b>     Razem: <b>{gm.TotalScore}</b>");
            sb.Append(gm.IsLastHouse
                ? "\n<color=#ffd54a>Enter – podsumowanie</color>"
                : $"\n<color=#ffd54a>Enter – następny dom ({gm.Sack.Count} prezentów do oddania)</color>");
            DrawCenterPanel("UCIEKŁEŚ KOMINEM!", sb.ToString(), 0.55f);
        }

        void DrawPlaying(GameManager gm)
        {
            var p = gm.player;
            float w = Screen.width, h = Screen.height, s = h / 1080f;

            // kryjówka: szpara w drzwiach tylko, gdy patrzysz w stronę pokoju
            if (p.IsHidden)
            {
                if (p.Interaction.LooksOutOfHideSpot)
                {
                    float slitH = 90f * s;
                    Fill(new Rect(0, 0, w, h / 2f - slitH / 2f), new Color(0, 0, 0, 0.96f));
                    Fill(new Rect(0, h / 2f + slitH / 2f, w, h / 2f), new Color(0, 0, 0, 0.96f));
                }
                else
                {
                    Fill(new Rect(0, 0, w, h), new Color(0.03f, 0.02f, 0.01f, 1f));
                    GUI.Label(new Rect(0, h * 0.45f, w, 40 * s), "<color=#777777>(wnętrze szafy – obróć się do drzwi)</color>", centerText);
                }
                var hunter = Resident.HunterOf(p.Interaction.HiddenIn);
                if (hunter != null)
                    GUI.Label(new Rect(0, h * 0.32f, w, 50 * s),
                        $"<color=#ff4040><b>{hunter.displayName} widział, gdzie się schowałeś! Uciekaj!</b></color>", centerMid);
            }

            // alarm i pościg
            if (gm.AlarmFlash > 0f)
                Fill(new Rect(0, 0, w, h), new Color(1f, 0f, 0f, 0.3f * gm.AlarmFlash * (0.6f + 0.4f * Mathf.Sin(Time.time * 20f))));
            if (Resident.AnyChasing)
            {
                float a = 0.35f + 0.2f * Mathf.Sin(Time.time * 8f);
                float b = 50f * s;
                var c = new Color(1f, 0f, 0f, a);
                Fill(new Rect(0, 0, w, b), c);
                Fill(new Rect(0, h - b, w, b), c);
                Fill(new Rect(0, 0, b, h), c);
                Fill(new Rect(w - b, 0, b, h), c);
                GUI.Label(new Rect(0, h * 0.12f, w, 60 * s), "<color=#ff4040><b>UCIEKAJ!</b></color>", centerMid);
            }

            // dyskretna podpowiedź zamiast starej listy w rogu (lista jest teraz fizycznym Listem do Mikołaja)
            var vm = LetterViewModel.I;
            string keyName = vm != null ? vm.toggleKey.ToString() : "Tab";
            string hint = vm != null && vm.IsShown
                ? $"<color=#ffd54a>[{keyName}] Schowaj list</color>"
                : $"<b>[{keyName}]</b> Lista  ({gm.House.shoppingList.Count - gm.ListRemaining}/{gm.House.shoppingList.Count})";
            if (!gm.Delivered)
            {
                bool randomTree = gm.House != null && gm.House.GetComponent<RandomTree>() != null;
                hint += randomTree
                    ? $"\n<color=#ffd54a>Prezenty pod choinkę ({gm.ToDeliver.Count}) – szukaj w domu!</color>"
                    : $"\n<color=#ffd54a>Prezenty pod choinkę: {gm.ToDeliver.Count}</color>";
            }
            var hintRect = new Rect(20 * s, 20 * s, (!gm.Delivered ? 420f : 270f) * s, (!gm.Delivered ? 82f : 48f) * s);
            Fill(hintRect, Panel);
            GUI.Label(Inset(hintRect, 10 * s), hint, text);

            // czas
            string timeCol = gm.TimeLeft < 20f ? "#ff5050" : "#ffffff";
            GUI.Label(new Rect(0, 14 * s, w, 70 * s), $"<color={timeCol}>{FormatTime(gm.TimeLeft)}</color>", centerMid);

            // wykrycie przez kamerę
            float det = SecurityCamera.MaxDetection;
            if (det > 0.01f)
            {
                var bar = new Rect(w / 2f - 160 * s, 86 * s, 320 * s, 18 * s);
                Fill(bar, Panel);
                Fill(new Rect(bar.x, bar.y, bar.width * det, bar.height), new Color(1f, 0.2f, 0.1f, 0.9f));
                GUI.Label(new Rect(0, 104 * s, w, 30 * s), "<color=#ff8060>KAMERA CIĘ WIDZI</color>", centerText);
            }

            // celownik i podpowiedź
            if (!p.IsHidden) Fill(new Rect(w / 2f - 3 * s, h / 2f - 3 * s, 6 * s, 6 * s), new Color(1, 1, 1, 0.8f));
            if (!string.IsNullOrEmpty(p.Interaction.Prompt))
                GUI.Label(new Rect(0, h * 0.56f, w, 50 * s), p.Interaction.Prompt, prompt);

            // komunikat
            var msg = gm.Message;
            if (msg != null) GUI.Label(new Rect(0, h * 0.25f, w, 60 * s), msg, centerMid);

            // kondycja
            if (p.Stamina < 0.999f)
            {
                var sb2 = new Rect(w / 2f - 120 * s, h - 40 * s, 240 * s, 12 * s);
                Fill(sb2, Panel);
                var col = p.Exhausted ? new Color(1f, 0.35f, 0.2f, 0.9f) : new Color(0.4f, 0.85f, 1f, 0.9f);
                Fill(new Rect(sb2.x, sb2.y, sb2.width * p.Stamina, sb2.height), col);
                GUI.Label(new Rect(0, h - 72 * s, w, 30 * s),
                    p.Exhausted ? "<color=#ff8060>zadyszka – odpocznij</color>" : "<color=#9ad0ff>kondycja</color>", centerText);
            }

            // status
            var status = new StringBuilder();
            status.Append(p.transform.position.y > 2.5f ? "Piętro" : "Parter");
            if (p.IsHidden) status.Append("   <color=#7CFC7C>SCHOWANY</color>");
            else if (p.IsCrouching) status.Append("   <color=#9ad0ff>kucasz (cicho)</color>");
            else if (p.IsSprinting) status.Append("   <color=#ffb060>biegniesz (głośno!)</color>");
            if (Time.time - NoiseSystem.LastNoiseTime < 0.6f) status.Append("   <color=#ff8060><b>HAŁAS!</b></color>");
            GUI.Label(new Rect(20 * s, h - 60 * s, w * 0.6f, 40 * s), status.ToString(), text);

            GUI.Label(new Rect(w * 0.42f, h - 46 * s, w * 0.58f - 20 * s, 30 * s),
                "WASD ruch · Shift bieg · C kucanie · E akcja · Tab list · Esc pauza", small);
        }

        // ------------------------------------------------------------------ pomocnicze

        void DrawCenterPanel(string header, string body, float heightFrac)
        {
            float w = Screen.width, h = Screen.height, s = h / 1080f;
            Fill(new Rect(0, 0, w, h), new Color(0, 0, 0, 0.35f));
            var r = new Rect(w / 2f - 450 * s, h * (0.5f - heightFrac / 2f), 900 * s, h * heightFrac);
            Fill(r, Panel);
            GUI.Label(new Rect(r.x, r.y + 20 * s, r.width, 70 * s), header, big);
            GUI.Label(new Rect(r.x + 40 * s, r.y + 100 * s, r.width - 80 * s, r.height - 120 * s), body, centerText);
        }

        static string Difficulty(int d) => d <= 0 ? "łatwy" : d == 1 ? "średni" : "trudny";

        static string FormatTime(float seconds)
        {
            int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{t / 60}:{t % 60:00}";
        }

        static Rect Inset(Rect r, float p) => new Rect(r.x + p, r.y + p, r.width - 2 * p, r.height - 2 * p);

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void BuildStyles()
        {
            if (title != null && Mathf.Approximately(builtForHeight, Screen.height)) return;
            builtForHeight = Screen.height;
            float s = Screen.height / 1080f;

            GUIStyle Make(int size, TextAnchor anchor, FontStyle fs = FontStyle.Normal)
            {
                var st = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(10, Mathf.RoundToInt(size * s)),
                    alignment = anchor,
                    richText = true,
                    wordWrap = true,
                    fontStyle = fs
                };
                st.normal.textColor = Color.white;
                return st;
            }

            title = Make(96, TextAnchor.MiddleCenter, FontStyle.Bold);
            big = Make(48, TextAnchor.MiddleCenter, FontStyle.Bold);
            big.normal.textColor = Gold;
            mid = Make(36, TextAnchor.MiddleLeft);
            centerMid = Make(40, TextAnchor.MiddleCenter, FontStyle.Bold);
            text = Make(26, TextAnchor.UpperLeft);
            centerText = Make(28, TextAnchor.UpperCenter);
            small = Make(20, TextAnchor.MiddleRight);
            small.normal.textColor = new Color(1, 1, 1, 0.6f);
            prompt = Make(30, TextAnchor.MiddleCenter, FontStyle.Bold);
            prompt.normal.textColor = Gold;
        }
    }
}

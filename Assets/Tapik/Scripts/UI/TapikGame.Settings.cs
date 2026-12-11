// "Mga Setting": volume sliders (all sound, music, effects) and fullscreen on desktop.
// Reachable from the main menu (Page.Settings) and the pause menu (pausePage "settings"). Values save immediately.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Tapik.UI.UIKit;

namespace Tapik.UI
{
    public partial class TapikGame
    {
        int wantFullscreen = -1;   // the fullscreen switch applies next frame, so the label follows the request

        /// <summary>Music and studio credits, shown in Settings.</summary>
        const string Credits =
            "Musika: <i>No Witnesses</i> at <i>The Friendly Haunted House</i> ni <b>Zolvi</b>  ·  <i>Weirdo</i> ni <b>Zambolino</b>\n" +
            "Musika sa laban, mga tunog at sining: orihinal, gawa ng <b>Schrodinger's Code</b>";

        void BuildSettings(Action onBack)
        {
            if (run == null) Backdrop(root, 0.5f);
            var dim = Box(root, new Color(0.02f, 0.01f, 0.04f, run == null ? 0.35f : 0.85f), "Settings");
            Stretch(dim.rectTransform);

            var panel = RBox(dim.transform, new Color(0.07f, 0.05f, 0.1f, 0.97f), "Panel", 1.2f);
            var prt = panel.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            bool desktop = !Application.isMobilePlatform;
            prt.sizeDelta = new Vector2(760, desktop ? 800 : 720);
            Frame(panel.transform, GoldDim, 2);

            var col = VCol(panel.transform, 18, TextAnchor.UpperCenter, 36);
            Stretch((RectTransform)col.transform);
            Size(Title(col.transform, "Mga Setting", 46), 660, 64);
            var line = Box(col.transform, GoldDim, "Line"); line.raycastTarget = false; Size(line, 420, 2);

            VolumeRow(col.transform, "Lahat ng Tunog", "All sound", TapikAudio.Master, v => TapikAudio.Master = v, null);
            VolumeRow(col.transform, "Musika", "Music", TapikAudio.Music, v => TapikAudio.Music = v, null);
            VolumeRow(col.transform, "Epekto", "Sound effects", TapikAudio.Effects, v => TapikAudio.Effects = v, "coin");

            if (desktop)
            {
                if (wantFullscreen < 0) wantFullscreen = UnityEngine.Screen.fullScreen ? 1 : 0;
                bool fs = wantFullscreen == 1;
                var b = MenuButton(col.transform, fs ? "FULLSCREEN: OO" : "FULLSCREEN: HINDI", Do(() => { wantFullscreen = 1 - wantFullscreen; UnityEngine.Screen.fullScreen = wantFullscreen == 1; }));
                Size(b, 560, 66);
            }

            var spacer = MakeRect("Spacer", col.transform); spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            // Credits for the licensed music (keep in sync with the files in Assets/Tapik/Resources/Music).
            var cl = Box(col.transform, new Color(1, 1, 1, 0.08f), "CreditsLine"); cl.raycastTarget = false; Size(cl, 560, 1);
            Size(Label(col.transform, "<b>MGA KREDITO</b>", 18, Gold), 660, 24);
            Size(Label(col.transform, Credits, 17, TextDim), 660, 92);
            var back = MenuButton(col.transform, "BUMALIK", Do(() => { PlayerPrefs.Save(); onBack(); }));
            Size(back, 560, 70);
        }

        /// <summary>A labelled slider row. <paramref name="preview"/> plays on release so effects volume can be heard.</summary>
        void VolumeRow(Transform parent, string name, string en, float value, Action<float> set, string preview)
        {
            var row = HRow(parent, 20, TextAnchor.MiddleLeft);
            Size(row, 660, 64);
            var l = Label(row.transform, "<b>" + name + "</b>\n<size=15><color=#a89c8c>" + en + "</color></size>", 24, TextMain, TextAnchor.MiddleLeft);
            Size(l, 220, 60);

            var holder = MakeRect("Slider", row.transform); Size(holder, 340, 40);
            var slider = holder.gameObject.AddComponent<Slider>();
            var bg = RBox(holder, new Color(0.03f, 0.02f, 0.05f, 1), "Track", 6f);
            var bgr = bg.rectTransform; bgr.anchorMin = new Vector2(0, 0.5f); bgr.anchorMax = new Vector2(1, 0.5f); bgr.sizeDelta = new Vector2(0, 12);
            Frame(bg.transform, GoldDim, 1);
            var fillArea = MakeRect("FillArea", holder); fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f); fillArea.sizeDelta = new Vector2(-12, 12);
            var fill = RBox(fillArea, Gold, "Fill", 6f); fill.raycastTarget = false;
            var frt = fill.rectTransform; frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0, 1); frt.sizeDelta = new Vector2(12, 0);
            var handleArea = MakeRect("HandleArea", holder); Stretch(handleArea, 14, 0, 14, 0);
            var handle = Box(handleArea, MoonCol, "Handle"); handle.sprite = Tex.Disc;
            var hrt = handle.rectTransform; hrt.sizeDelta = new Vector2(30, 30);
            Icon(handle.transform, Icons.Ring, Gold, 30);

            slider.fillRect = frt; slider.handleRect = hrt; slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 1;
            slider.value = value;

            var pct = Label(row.transform, Mathf.RoundToInt(value * 100) + "%", 22, Gold, TextAnchor.MiddleRight);
            Size(pct, 64, 40);
            slider.onValueChanged.AddListener(v => { set(v); pct.text = Mathf.RoundToInt(v * 100) + "%"; });
            if (preview != null)
            {
                var up = holder.gameObject.AddComponent<SliderRelease>();
                up.OnRelease = () => TapikAudio.Play(preview);
            }
        }
    }

    /// <summary>Calls OnRelease when the pointer lets go of the slider.</summary>
    public class SliderRelease : MonoBehaviour, IPointerUpHandler
    {
        public Action OnRelease;
        public void OnPointerUp(PointerEventData e) { if (OnRelease != null) OnRelease(); }
    }
}

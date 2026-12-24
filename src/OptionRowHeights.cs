using System;
using System.Reflection;
using BigAmbitions.Mods;
using BigAmbitions.ModsInternal;
using HARTModPack.Core;
using HarmonyLib;
using Localizor.LanguageChangeEvent;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HARTModPack
{
    // Build 3682 gives every header row on the Mods page one line's height, so wrapped text runs into the rows around it.
    // This makes the pack's own header rows as tall as their text. Other mods' rows are never touched.
    static class OptionRowHeights
    {
        static readonly Harmony harmony = new Harmony("hartmodpack.ui.rowheights");
        static bool warned;

        internal static MethodBase ResolveHook()
        {
            return typeof(ModOptionsHeaderControl).GetMethod("Initialize", new[] { typeof(ModOption) });
        }

        public static void Start()
        {
            try { harmony.Patch(ResolveHook(), postfix: new HarmonyMethod(typeof(OptionRowHeights), nameof(AfterInitialize))); }
            catch (Exception ex) { Warn(ex.GetType().Name + ": " + ex.Message); }
        }

        public static void Stop() { harmony.UnpatchAll(harmony.Id); warned = false; }

        static void AfterInitialize(ModOptionsHeaderControl __instance, ModOption option)
        {
            if (!StatusPage.Owns(option)) return;
            try
            {
                var label = __instance.GetComponentInChildren<TextLocalizationComponent>(true);
                if (label == null) { Warn("the native header text was not found"); return; }
                __instance.gameObject.AddComponent<GrowingRow>().Attach(label.TextContainer);
            }
            catch (Exception ex) { Warn(ex.GetType().Name + ": " + ex.Message); }
        }

        internal static void Warn(string message)
        {
            if (warned) return;
            warned = true;
            Log.Warn("Long lines on the Mods page may overlap: " + message);
        }
    }

    // Neither the page nor the row controls its children's heights, so the sizes set here stay. The row's width is only
    // known after the first layout, and the text changes on an open page, so this looks again whenever either is new.
    sealed class GrowingRow : MonoBehaviour
    {
        const float Unwrapped = 100000f;

        RectTransform row, box;
        TMP_Text text;
        float rowHeight, boxHeight; // the game's own heights, for one line
        string measuredText;
        float measuredWidth;

        internal void Attach(TMP_Text label)
        {
            text = label;
            row = (RectTransform)transform;
            box = label.rectTransform;
            rowHeight = row.rect.height;
            boxHeight = box.rect.height;
        }

        void LateUpdate()
        {
            if (text == null) return;
            float width = box.rect.width;
            if (width <= 0f || (width == measuredWidth && text.text == measuredText)) return;
            measuredWidth = width;
            measuredText = text.text;
            try
            {
                float extra = RowLayout.ExtraHeight(text.GetPreferredValues(measuredText, Unwrapped, Unwrapped).y, text.GetPreferredValues(measuredText, width, Unwrapped).y);
                box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, boxHeight + extra);
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight + extra);
                LayoutRebuilder.MarkLayoutForRebuild(row);
            }
            catch (Exception ex)
            {
                enabled = false;
                OptionRowHeights.Warn(ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}

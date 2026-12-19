using System.Collections;
using System.Reflection;
using BrilliantSkies.Ftd.Maps.CommandView;
using BrilliantSkies.PlayerProfiles;
using HarmonyLib;
using UnityEngine;

namespace StrategicMapIcons
{
    /// <summary>
    /// Adds a display style cycle toggle to the vanilla Command Map Legend ("MAP KEY") so players can
    /// switch between Arcade icons, Arcade + NATO cards, and Vanilla NATO cards directly on the map.
    /// </summary>
    [HarmonyPatch(typeof(MapLegend))]
    public static class MapLegendPatch
    {
        private const float SampleGap = 7f;

        private static readonly Color HeadingColor = new Color(0.91f, 0.78f, 0.29f, 1f);
        private static readonly Color BodyColor = new Color(0.78f, 0.82f, 0.84f, 1f);
        private static readonly Color FootnoteColor = new Color(0.55f, 0.59f, 0.62f, 1f);

        private static readonly FieldInfo? _rowsField = AccessTools.Field(typeof(MapLegend), "_rows");

        private static readonly AccessTools.FieldRef<MapLegend, float> _rowHeightRef =
            AccessTools.FieldRefAccess<MapLegend, float>("_rowHeight");

        private static readonly AccessTools.FieldRef<MapLegend, float> _contentWidthRef =
            AccessTools.FieldRefAccess<MapLegend, float>("_contentWidth");

        private static readonly AccessTools.FieldRef<MapLegend, GUIStyle> _bodyRef =
            AccessTools.FieldRefAccess<MapLegend, GUIStyle>("_body");

        private static readonly GUIContent _measureContent = new GUIContent();

        [HarmonyPatch("TotalRowHeight")]
        [HarmonyPostfix]
        public static void Postfix_TotalRowHeight(MapLegend __instance, ref float __result)
        {
            if (!HasLegendRows(__instance))
            {
                return;
            }

            float rowHeight = _rowHeightRef(__instance);
            float contentWidth = _contentWidthRef(__instance);
            GUIStyle? bodyStyle = _bodyRef(__instance);
            __result += ComputeToggleRowHeight(rowHeight, contentWidth, bodyStyle, GetCurrentLabel());
        }

        [HarmonyPatch("DrawRows")]
        [HarmonyPostfix]
        public static void Postfix_DrawRows(MapLegend __instance, float left, ref float y)
        {
            if (!HasLegendRows(__instance))
            {
                return;
            }

            float rowHeight = _rowHeightRef(__instance);
            float contentWidth = _contentWidthRef(__instance);
            GUIStyle? bodyStyle = _bodyRef(__instance);
            if (bodyStyle == null)
            {
                return;
            }

            string label = GetCurrentLabel();
            float height = ComputeToggleRowHeight(rowHeight, contentWidth, bodyStyle, label);
            float boxSize = GetToggleBoxSize(rowHeight);
            bool isChecked = SMI_ModSettings.Enabled && SMI_ModSettings.DisplayStyle != MapIconDisplayStyle.VanillaNato;

            Rect boxRect = new Rect(left, y + (height - boxSize) * 0.5f, boxSize, boxSize);
            DrawTinted(boxRect, Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.45f));
            DrawEdge(boxRect, isChecked ? HeadingColor : FootnoteColor);

            if (isChecked)
            {
                float inset = boxSize * 0.27f;
                DrawTinted(
                    new Rect(boxRect.x + inset, boxRect.y + inset, boxSize - inset * 2f, boxSize - inset * 2f),
                    Texture2D.whiteTexture,
                    HeadingColor);
            }

            float textX = left + boxSize + SampleGap;
            float textWidth = Mathf.Max(10f, contentWidth - boxSize - SampleGap);
            Color prevColor = GUI.color;
            GUI.color = isChecked ? BodyColor : FootnoteColor;
            GUI.Label(new Rect(textX, y, textWidth, height), label, bodyStyle);
            GUI.color = prevColor;

            if (GUI.Button(new Rect(left, y, contentWidth, height), GUIContent.none, GUIStyle.none))
            {
                CycleDisplayStyle();
            }

            y += height;
        }

        private static bool HasLegendRows(MapLegend instance)
        {
            if (instance == null || _rowsField == null)
            {
                return false;
            }

            return (_rowsField.GetValue(instance) as ICollection)?.Count > 0;
        }

        private static float GetToggleBoxSize(float rowHeight)
        {
            return Mathf.Max(11f, rowHeight * 0.72f);
        }

        private static float ComputeToggleRowHeight(float rowHeight, float contentWidth, GUIStyle? bodyStyle, string label)
        {
            float boxSize = GetToggleBoxSize(rowHeight);
            float textWidth = Mathf.Max(10f, contentWidth - boxSize - SampleGap);
            float textHeight = rowHeight;
            if (bodyStyle != null)
            {
                _measureContent.text = label;
                _measureContent.image = null;
                textHeight = Mathf.Max(rowHeight, bodyStyle.CalcHeight(_measureContent, textWidth));
            }
            return textHeight + 2f;
        }

        /// <summary>
        /// Returns the display label shown in the Map Key toggle row for the current display style.
        /// </summary>
        private static string GetCurrentLabel()
        {
            if (!SMI_ModSettings.Enabled)
            {
                return "Arcade icons (disabled)";
            }

            return SMI_ModSettings.DisplayStyle switch
            {
                MapIconDisplayStyle.Arcade => "Arcade icons",
                MapIconDisplayStyle.ArcadeInNatoCard => "Arcade + NATO cards",
                MapIconDisplayStyle.VanillaNato => "Vanilla NATO icons",
                _ => "Arcade + NATO cards"
            };
        }

        /// <summary>
        /// Cycles the active map icon display style and persists the selection to the player profile.
        /// Re-enables custom icons into the default Arcade + NATO cards style when currently disabled.
        /// </summary>
        private static void CycleDisplayStyle()
        {
            MapIconDisplayStyle nextStyle;
            if (!SMI_ModSettings.Enabled)
            {
                // Restore the default display style when re-enabling from a disabled state.
                SMI_ModSettings.Enabled = true;
                nextStyle = MapIconDisplayStyle.ArcadeInNatoCard;
            }
            else
            {
                nextStyle = SMI_ModSettings.DisplayStyle switch
                {
                    MapIconDisplayStyle.Arcade => MapIconDisplayStyle.ArcadeInNatoCard,
                    MapIconDisplayStyle.ArcadeInNatoCard => MapIconDisplayStyle.VanillaNato,
                    _ => MapIconDisplayStyle.Arcade
                };
            }

            SMI_ModSettings.DisplayStyle = nextStyle;

            SMI_ModSettingsConfiguration? config = SMI_ModSettingsConfiguration.Get();
            if (config != null)
            {
                config.Enabled = SMI_ModSettings.Enabled;
                config.DisplayStyle = nextStyle;
                ProfileManager.Instance?.Save((IProfileModule m) => m == config);
            }
        }

        private static void DrawTinted(Rect rect, Texture texture, Color tint)
        {
            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture);
            GUI.color = prev;
        }

        private static void DrawEdge(Rect rect, Color color)
        {
            DrawTinted(new Rect(rect.x, rect.y, rect.width, 1f), Texture2D.whiteTexture, color);
            DrawTinted(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), Texture2D.whiteTexture, color);
            DrawTinted(new Rect(rect.x, rect.y, 1f, rect.height), Texture2D.whiteTexture, color);
            DrawTinted(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), Texture2D.whiteTexture, color);
        }
    }
}

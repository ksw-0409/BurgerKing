using System;
using UnityEditor;
using UnityEngine;

namespace BurgerCoop.MiniGames.Editor
{
    // 재료 버튼을 클릭하면 위에 하나씩 쌓이는 레시피 인스펙터.
    [CustomEditor(typeof(StackRecipe))]
    public class StackRecipeEditor : UnityEditor.Editor
    {
        private static string NameOf(IngredientType type) => IngredientVisuals.NameOf(type);
        private static Color ColorOf(IngredientType type) => IngredientVisuals.ColorOf(type);

        private static GUIStyle ColoredStyle(Color bg, bool _)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
            };
            float luminance = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
            Color text = luminance > 0.55f ? Color.black : Color.white;
            style.normal.textColor = text;
            style.hover.textColor = text;
            style.active.textColor = text;
            return style;
        }

        private static void ColoredLabel(string text, Color bg, params GUILayoutOption[] options)
        {
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), EditorStyles.label, options);
            EditorGUI.DrawRect(rect, bg);
            var style = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
            };
            style.normal.textColor = ColoredStyle(bg, false).normal.textColor;
            GUI.Label(rect, text, style);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawPropertiesExcluding(serializedObject, "m_Script", "ingredients");

            var list = serializedObject.FindProperty("ingredients");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("재료 추가 (클릭하면 맨 위에 쌓임)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("윗빵은 넣지 않는다. 쌓기에서 마지막에 윗빵을 덮으면 끝난다", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (IngredientType type in Enum.GetValues(typeof(IngredientType)))
                {
                    if (!IngredientVisuals.IsRecipeIngredient(type)) continue;
                    var color = ColorOf(type);
                    var prev = GUI.backgroundColor;
                    GUI.backgroundColor = color;
                    if (GUILayout.Button(NameOf(type), ColoredStyle(color, false), GUILayout.Height(28)))
                    {
                        int i = list.arraySize;
                        list.arraySize = i + 1;
                        list.GetArrayElementAtIndex(i).intValue = (int)type;
                    }
                    GUI.backgroundColor = prev;
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"현재 순서 ({list.arraySize}층, 위가 맨 위)", EditorStyles.boldLabel);

            int removeAt = -1;
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                var type = (IngredientType)list.GetArrayElementAtIndex(i).intValue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"{i + 1}", GUILayout.Width(24));
                    ColoredLabel(NameOf(type), ColorOf(type), GUILayout.Height(20));
                    if (GUILayout.Button("x", GUILayout.Width(24))) removeAt = i;
                }
            }
            if (removeAt >= 0) list.DeleteArrayElementAtIndex(removeAt);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(list.arraySize == 0))
                {
                    if (GUILayout.Button("맨 위 한 칸 빼기"))
                        list.DeleteArrayElementAtIndex(list.arraySize - 1);
                    if (GUILayout.Button("전부 비우기"))
                        list.arraySize = 0;
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}

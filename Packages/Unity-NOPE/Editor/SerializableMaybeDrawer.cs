using System;
using NOPE.Runtime.UnityKit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace NOPE.Editor
{
    /// <summary>
    /// Draws a <see cref="SerializableMaybe{T}"/> field as a toggle followed by the value, which is disabled while the
    /// toggle is off (#85). UI Toolkit inspectors use <see cref="CreatePropertyGUI"/>; IMGUI ones, such as a custom
    /// editor that draws with <c>EditorGUILayout.PropertyField</c>, use <see cref="OnGUI"/>.
    /// </summary>
    /// <remarks>
    /// The value keeps its own drawer and label, moved right by the toggle; the label width shrinks by the same amount,
    /// so the value lines up with the fields around it. A value with children (a struct or class) keeps its foldout.
    /// </remarks>
    [CustomPropertyDrawer(typeof(SerializableMaybe<>))]
    internal sealed class SerializableMaybeDrawer : PropertyDrawer
    {
        // The serialized fields of SerializableMaybe<T>: renaming them there loses saved data, so they stay.
        internal const string HasValueName = "_hasValue";
        internal const string ValueName = "_value";

        internal const string UssClassName = "nope-serializable-maybe";
        internal const string ToggleUssClassName = UssClassName + "__toggle";
        internal const string ValueUssClassName = UssClassName + "__value";

        private const string ToggleTooltip = "Has a value. When off, the value is kept but ToMaybe() returns None.";
        private const string NotSerialized = "(Unity does not serialize this type)";

        private static readonly GUIContent ToggleLabel = new GUIContent(string.Empty, ToggleTooltip);
        private static readonly GUIContent NotSerializedLabel = new GUIContent(NotSerialized);

        // The width of the toggle and the space after it.
        internal const float ToggleWidth = 18f;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var hasValue = property.FindPropertyRelative(HasValueName);
            var value = property.FindPropertyRelative(ValueName);

            var row = new VisualElement();
            row.AddToClassList(UssClassName);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;

            var toggle = new Toggle { bindingPath = hasValue.propertyPath, tooltip = ToggleTooltip };
            toggle.AddToClassList(ToggleUssClassName);
            toggle.style.flexShrink = 0;
            row.Add(toggle);

            if (value == null)
            {
                toggle.SetEnabled(false);
                row.Add(new Label(property.displayName + " " + NotSerialized));
                return row;
            }

            var field = new PropertyField(value, property.displayName) { tooltip = property.tooltip };
            field.AddToClassList(ValueUssClassName);
            field.style.flexGrow = 1;
            field.style.flexShrink = 1;
            field.style.minWidth = 0;
            field.SetEnabled(Enabled(hasValue));
            // Follow _hasValue directly instead of ChangeEvent<bool>: Unity suppresses ChangeEvent on mixed
            // multi-object syncs (AssignValueToFieldWithoutNotify) and skips it when target[0] is unchanged.
            // TrackSerializedObjectValue catches mixed-state flips even when target[0] stays false (Unity 6).
            if (hasValue.serializedObject.isEditingMultipleObjects)
            {
                var hasValuePath = hasValue.propertyPath;
                row.TrackSerializedObjectValue(hasValue.serializedObject, so =>
                {
                    var prop = so.FindProperty(hasValuePath);
                    if (prop != null)
                    {
                        Sync(toggle, field, prop);
                    }
                });

                // Unity 2022.3 does not bump the SerializedObject's version when only a secondary target changes (B
                // turned off while target[0] stays off), so neither TrackSerializedObjectValue nor the toggle's binding
                // runs, and the toggle would stay mixed. Poll _hasValue at every update of the panel, while several
                // objects are edited: two property reads, and the UI is written only when they disagree with it. A
                // longer interval would leave the drawer stale for that long after each such change. The element's
                // scheduler pauses the poll while the row is detached from a panel and resumes it on attach.
                IVisualElementScheduledItem poll = null;
                poll = row.schedule.Execute(() =>
                {
                    try
                    {
                        Sync(toggle, field, hasValue);
                    }
                    catch (NullReferenceException)
                    {
                        // The SerializedObject was disposed ("SerializedObject of SerializedProperty has been
                        // Disposed."), as Unity's own bindings expect too: it never comes back, so stop polling.
                        poll.Pause();
                    }
                }).Every(0);
            }
            else
            {
                row.TrackPropertyValue(hasValue, prop => Sync(toggle, field, prop));
            }
            row.Add(field);
            return row;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var value = property.FindPropertyRelative(ValueName);
            return value == null ? EditorGUIUtility.singleLineHeight : EditorGUI.GetPropertyHeight(value, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var hasValue = property.FindPropertyRelative(HasValueName);
            var value = property.FindPropertyRelative(ValueName);

            label = EditorGUI.BeginProperty(position, label, property);
            var indentLevel = EditorGUI.indentLevel;
            var labelWidth = EditorGUIUtility.labelWidth;
            try
            {
                var line = EditorGUI.IndentedRect(position);
                EditorGUI.indentLevel = 0;
                var toggleRect = new Rect(line.x, position.y, ToggleWidth, EditorGUIUtility.singleLineHeight);
                using (new EditorGUI.DisabledScope(value == null))
                {
                    EditorGUI.PropertyField(toggleRect, hasValue, ToggleLabel);
                }

                var valueRect = new Rect(line.x + ToggleWidth, position.y, Mathf.Max(0f, line.width - ToggleWidth), position.height);
                EditorGUIUtility.labelWidth = Mathf.Max(0f, labelWidth - (valueRect.x - position.x));
                if (value == null)
                {
                    EditorGUI.LabelField(valueRect, label, NotSerializedLabel);
                    return;
                }

                using (new EditorGUI.DisabledScope(!Enabled(hasValue)))
                {
                    EditorGUI.PropertyField(valueRect, value, label, true);
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
                EditorGUI.indentLevel = indentLevel;
                EditorGUI.EndProperty();
            }
        }

        // With several objects selected, a mixed toggle leaves the value editable.
        private static bool Enabled(SerializedProperty hasValue) => hasValue.boolValue || hasValue.hasMultipleDifferentValues;

        // The toggle's mixed state and the value's enabled state, from _hasValue. The toggle's binding shows the mixed
        // state too, but not after every change (see the poll above); so the drawer sets it, on every version. A toggle
        // that stops being mixed also takes the value again: the binding does not write a value into a field that shows
        // the mixed state, so the one it holds can be stale. Nothing is written when the UI already agrees.
        // IMGUI needs none of this: EditorGUI.PropertyField sets EditorGUI.showMixedValue from the property on every
        // repaint.
        private static void Sync(Toggle toggle, PropertyField field, SerializedProperty hasValue)
        {
            var mixed = hasValue.hasMultipleDifferentValues;
            var on = hasValue.boolValue;
            if (!mixed && toggle.value != on)
            {
                toggle.SetValueWithoutNotify(on);
            }

            if (toggle.showMixedValue != mixed)
            {
                toggle.showMixedValue = mixed;
            }

            var enabled = on || mixed;
            if (field.enabledSelf != enabled)
            {
                field.SetEnabled(enabled);
            }
        }
    }
}

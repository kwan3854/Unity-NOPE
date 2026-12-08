// Drawers shipped by the "library" package. DrawerLog lives here so that user-side drawers can log too.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace SerProbe.Pkg.Editor
{
    public static class DrawerLog
    {
        public static readonly List<string> Hits = new List<string>();
        public static void Hit(string drawer, string method, SerializedProperty p) => Hits.Add(drawer + "." + method + "@" + p.propertyPath);
    }

    // Every probe drawer returns its own height so that EditorGUI.GetPropertyHeight tells which drawer ran.
    public abstract class LoggingDrawer : PropertyDrawer
    {
        protected abstract float Marker { get; }
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            DrawerLog.Hit(GetType().Name, "GetPropertyHeight", property);
            return Marker;
        }
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            DrawerLog.Hit(GetType().Name, "OnGUI", property);
            var has = property.FindPropertyRelative("hasValue");
            var val = property.FindPropertyRelative("value");
            if (has != null) has.boolValue = EditorGUI.Toggle(new Rect(position.x, position.y, 20, 18), has.boolValue);
            if (val != null && has != null && has.boolValue) EditorGUI.PropertyField(new Rect(position.x + 22, position.y, position.width - 22, position.height), val, label, true);
        }
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            DrawerLog.Hit(GetType().Name, "CreatePropertyGUI", property);
            var root = new VisualElement { name = "drawer-" + GetType().Name };
            root.Add(new Label(property.displayName));
            return root;
        }
    }

    [CustomPropertyDrawer(typeof(PkgOpt<>))] public sealed class PkgOptDrawer : LoggingDrawer { protected override float Marker => 201; }
    [CustomPropertyDrawer(typeof(PkgOpt2<>))] public sealed class PkgOpt2Drawer : LoggingDrawer { protected override float Marker => 202; }
}

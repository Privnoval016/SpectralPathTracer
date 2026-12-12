using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // a dropdown of the field type's subclasses since Unity can store a [SerializeReference] field but can't create one
    [CustomPropertyDrawer(typeof(SubclassPickerAttribute))]
    public class SubclassPickerDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            List<Type> types = Subclasses(fieldInfo.FieldType);
            var names = new string[types.Count + 1];
            names[0] = "None";

            int current = 0;
            for (int i = 0; i < types.Count; i++)
            {
                names[i + 1] = ObjectNames.NicifyVariableName(types[i].Name);
                if (property.managedReferenceFullTypename == FullTypename(types[i]))
                    current = i + 1;
            }

            EditorGUI.BeginProperty(position, label, property);

            // the popup goes first since imgui hands a click to the first control that wants it, and a default
            // property field's foldout header spans the whole row so it would eat the click meant for the popup
            float line = EditorGUIUtility.singleLineHeight;
            var popup = new Rect(position.x + EditorGUIUtility.labelWidth, position.y, position.width - EditorGUIUtility.labelWidth, line);
            int picked = EditorGUI.Popup(popup, current, names);
            if (picked != current)
                property.managedReferenceValue = picked == 0 ? null : Activator.CreateInstance(types[picked - 1]);

            // the foldout only gets the label's width so it never overlaps the popup
            var foldout = new Rect(position.x, position.y, EditorGUIUtility.labelWidth, line);
            bool hasValue = property.managedReferenceValue != null;
            if (hasValue)
                property.isExpanded = EditorGUI.Foldout(foldout, property.isExpanded, label, true);
            else
                EditorGUI.LabelField(foldout, label);

            if (hasValue && property.isExpanded)
                DrawChildren(position, property);

            EditorGUI.EndProperty();
        }

        #region Helpers

        // the picked subclass's own fields, one indent in under the header, nested pickers draw themselves
        private static void DrawChildren(Rect position, SerializedProperty property)
        {
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float y = position.y + EditorGUIUtility.singleLineHeight + spacing;

            EditorGUI.indentLevel++;
            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            bool enterChildren = true;
            while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
            {
                enterChildren = false;
                float height = EditorGUI.GetPropertyHeight(child, true);
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, height), child, true);
                y += height + spacing;
            }
            EditorGUI.indentLevel--;
        }

        private static List<Type> Subclasses(Type baseType)
        {
            var types = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom(baseType))
            {
                if (!type.IsAbstract && !type.IsGenericType)
                    types.Add(type);
            }


            return types;
        }

        // what Unity stores, the assembly name then the full type name
        private static string FullTypename(Type type)
        {
            return $"{type.Assembly.GetName().Name} {type.FullName}";
        }

        #endregion
    }
}

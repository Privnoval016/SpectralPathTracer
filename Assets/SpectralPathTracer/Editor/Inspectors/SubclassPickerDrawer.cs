using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpectralPathTracer
{
    // a dropdown of the field type's subclasses, since Unity can store a [SerializeReference] field but can't create one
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

            EditorGUI.PropertyField(position, property, label, true);

            // drawn last over where the value would be, so it stays on top and the field's children still fold out below
            var popup = new Rect(position.x + EditorGUIUtility.labelWidth, position.y, position.width - EditorGUIUtility.labelWidth, EditorGUIUtility.singleLineHeight);
            int picked = EditorGUI.Popup(popup, current, names);
            if (picked != current)
                property.managedReferenceValue = picked == 0 ? null : Activator.CreateInstance(types[picked - 1]);
        }

        #region Helpers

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

        // the form Unity stores, the assembly name then the full type name
        private static string FullTypename(Type type)
        {
            return $"{type.Assembly.GetName().Name} {type.FullName}";
        }

        #endregion
    }
}

using UnityEditor;
using UnityEngine;

namespace Endfield.Buildings.Editor
{
    /// <summary>
    /// 显示标准序列化字段和静态配置错误，不自动改写配置身份。
    /// </summary>
    [CustomEditor(typeof(BuildingDefinition))]
    [CanEditMultipleObjects]
    public sealed class BuildingDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            foreach (Object inspectedTarget in targets)
            {
                BuildingDefinition definition = (BuildingDefinition)inspectedTarget;

                if (!definition.TryValidate(out string error))
                {
                    string prefix = targets.Length > 1 ? definition.name + ": " : string.Empty;
                    EditorGUILayout.HelpBox(prefix + error, MessageType.Error);
                }
            }
        }
    }
}

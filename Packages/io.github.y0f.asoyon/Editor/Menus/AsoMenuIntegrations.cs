// asoyon by y0f (jonathan)
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public static class AsoMenuIntegrations
    {
        public const string MENU = "Tools/asoyon/Set Up Integrations";

        [MenuItem(MENU, false, 100)]
        private static void Open()
        {
            GameObject selected = Selection.activeGameObject;
            AsoIntegrationWindow.Open(selected != null ? selected.GetComponentInParent<AsoConfig>(true) : null);
        }
    }
}

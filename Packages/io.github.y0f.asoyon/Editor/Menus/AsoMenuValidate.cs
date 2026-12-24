// asoyon by y0f (jonathan)
using UnityEditor;

namespace Asoyon.Editor
{
    public static class AsoMenuValidate
    {
        public const string MENU = "Tools/asoyon/Validate Scene";

        [MenuItem(MENU, false, 1)]
        private static void Open()
        {
            AsoValidatorWindow.Open();
        }
    }
}

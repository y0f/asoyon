// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    // One of the packages asoyon can connect to, as the setup window shows it.
    public abstract class AsoIntegration
    {
        public abstract string Name { get; }

        // The type whose presence means that the package is installed.
        public abstract string Type { get; }

        // What the creator gets from it.
        public abstract string Purpose { get; }

        public bool Installed => AsoForeign.Find(Type) != null;

        private AsoConfig failedFor;
        private string problem;

        // Why the last setup of this player did not work.
        public string Problem(AsoConfig config)
        {
            return failedFor == config ? problem : null;
        }

        public void Report(AsoConfig config, string message)
        {
            failedFor = config;
            problem = message;
        }

        // What the setup would change, in words a creator understands. Empty: this player is connected.
        public abstract List<string> Open(AsoConfig config);

        // What the setup cannot do, or what is worth knowing.
        public virtual List<string> Notes(AsoConfig config)
        {
            return new List<string>();
        }

        public abstract void Setup(AsoConfig config);

        // Whether something of this package in the scene already belongs to the player.
        public abstract bool Uses(AsoConfig config);

        public virtual void DrawOptions(AsoConfig config)
        {
        }

        // The player's textures became other assets.
        public virtual void Follow(AsoConfig config, Texture from, Texture to)
        {
        }

        protected static Scene SceneOf(AsoConfig config)
        {
            return config.gameObject.scene;
        }

        protected static T[] Parts<T>(AsoConfig config, System.Func<T, AsoConfig> reference) where T : Component
        {
            return AsoSceneProcessor.InScene<T>(SceneOf(config)).Where(item => AsoConfigEditor.Owner(item, reference(item)) == config).ToArray();
        }

        protected static AsoScreen[] FlatScreens(AsoConfig config)
        {
            return Parts<AsoScreen>(config, screen => screen.config).Where(screen => screen.kind == AsoScreenKind.Flat && screen.GetComponent<Renderer>() != null).ToArray();
        }

        protected static float Area(AsoScreen screen)
        {
            Vector2 size = AsoScreenShape.FaceOf(screen).Size;
            return size.x * size.y;
        }

        // The one that lights the room. A screen that is switched off comes last.
        protected static AsoScreen Largest(IEnumerable<AsoScreen> screens)
        {
            return screens.OrderBy(screen => screen.gameObject.activeInHierarchy ? 0 : 1).ThenByDescending(Area).FirstOrDefault();
        }

        // The texture to hand out. Of two players that share one, the other would go on drawing into it.
        protected static CustomRenderTexture OwnOutput(AsoConfig config)
        {
            if (AsoPlayerTextures.Shared(config)) AsoPlayerTextures.MakeOwn(config);
            return AsoPlayerTextures.Output(config);
        }

        // What is carried around has to be marked as moving, for LTCGI and for Light Volumes.
        protected static bool Moves(AsoScreen screen)
        {
            return screen.GetComponentInParent<Rigidbody>(true) != null || screen.GetComponentInParent<VRC.SDKBase.VRC_Pickup>(true) != null;
        }

        protected static void Record(Object target, string action)
        {
            Undo.RecordObject(target, action);
        }

        protected static void Changed(Object target)
        {
            EditorUtility.SetDirty(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
    }
}

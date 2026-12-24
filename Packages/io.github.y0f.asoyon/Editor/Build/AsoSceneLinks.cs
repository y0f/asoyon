// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.Linq;
using UdonSharp;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    // Which player every screen, speaker, panel and receiver of a scene belongs to. In this order: the reference on the
    // component, the player it lies under, the only player of the scene.
    public sealed class AsoSceneLinks
    {
        public sealed class Links
        {
            public readonly List<AsoScreen> Screens = new List<AsoScreen>();
            public readonly List<AsoSpeaker> Speakers = new List<AsoSpeaker>();
            public readonly List<AsoUI> Panels = new List<AsoUI>();
            public readonly List<AsoShortcuts> Shortcuts = new List<AsoShortcuts>();
            public readonly List<AsoOverlay> Overlays = new List<AsoOverlay>();
            public readonly List<AsoListener> Listeners = new List<AsoListener>();
            public readonly List<AsoGraphBridge> Bridges = new List<AsoGraphBridge>();
            public readonly List<AsoLocalizedText> Texts = new List<AsoLocalizedText>();

            // The behaviours of the package that serve this player and are not part of it.
            public IEnumerable<UdonSharpBehaviour> Receivers()
            {
                return Panels.Cast<UdonSharpBehaviour>().Concat(Shortcuts).Concat(Overlays).Concat(Bridges);
            }
        }

        private readonly Dictionary<AsoConfig, Links> byConfig = new Dictionary<AsoConfig, Links>();
        private readonly Dictionary<AsoPlayer, AsoConfig> byPlayer = new Dictionary<AsoPlayer, AsoConfig>();
        private readonly AsoConfig only;

        public AsoSceneLinks(Scene scene, List<AsoPlayerParts> players)
        {
            foreach (AsoPlayerParts parts in players)
            {
                byConfig.Add(parts.Config, new Links());
                byPlayer.Add(parts.Player, parts.Config);
            }
            only = players.Count == 1 ? players[0].Config : null;

            Collect(scene, links => links.Screens, screen => screen.config);
            Collect(scene, links => links.Speakers, speaker => speaker.config);
            Collect(scene, links => links.Panels, panel => Config(panel.player));
            Collect(scene, links => links.Shortcuts, shortcuts => Config(shortcuts.player) ?? OfPanel(shortcuts));
            Collect(scene, links => links.Overlays, overlay => Config(overlay.player) ?? OfPanel(overlay));
            Collect(scene, links => links.Bridges, bridge => Config(bridge.player));
            Collect(scene, links => links.Texts, OfPanel);

            foreach (AsoPlayerParts parts in players)
            {
                Links links = byConfig[parts.Config];
                IEnumerable<AsoListener> below = parts.Config.GetComponentsInChildren<AsoListener>(true).Where(l => !(l is AsoUI));
                foreach (AsoListener listener in links.Panels.Concat(below).Concat(parts.Config.listeners))
                {
                    if (listener != null && !links.Listeners.Contains(listener)) links.Listeners.Add(listener);
                }
            }
        }

        public Links Of(AsoPlayerParts parts)
        {
            return byConfig[parts.Config];
        }

        private AsoConfig Config(AsoPlayer player)
        {
            return player != null && byPlayer.TryGetValue(player, out AsoConfig config) ? config : null;
        }

        // What lies in a panel belongs to the player of that panel.
        private AsoConfig OfPanel(Component item)
        {
            AsoUI panel = item.GetComponentInParent<AsoUI>(true);
            return panel != null ? Config(panel.player) : null;
        }

        private void Collect<T>(Scene scene, Func<Links, List<T>> list, Func<T, AsoConfig> reference) where T : Component
        {
            foreach (T item in AsoSceneProcessor.InScene<T>(scene))
            {
                AsoConfig config = reference(item);
                if (config == null) config = item.GetComponentInParent<AsoConfig>(true);
                if (config == null) config = only;
                if (config != null && byConfig.TryGetValue(config, out Links links)) list(links).Add(item);
                else Debug.LogWarning("[asoyon] ASO0009: " + typeof(T).Name + " on '" + AsoPlayerParts.PathOf(item) + "' belongs to no player. Set its player.", item);
            }
        }
    }
}

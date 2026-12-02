// Gives every button under a screen the tactile press (PressFeel), including the ones it rebuilds as its state changes
// (a planner's cards, a route's stops): a light scan four times a second while the screen is open.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AiOn.UI.Polish
{
    public sealed class PressFeelAuto : MonoBehaviour
    {
        float _next;
        bool _sounds = true;

        public static PressFeelAuto On(Component root, bool sounds = true)
        {
            if (!root) return null;
            if (!root.TryGetComponent(out PressFeelAuto a)) a = root.gameObject.AddComponent<PressFeelAuto>(); // not ??: Unity's fake null
            a._sounds = sounds;
            a.Scan();
            return a;
        }

        static readonly List<Button> Found = new(); // reused: the scan allocates nothing

        void Scan()
        {
            Found.Clear();
            GetComponentsInChildren(true, Found);
            foreach (var b in Found)
                if (!b.TryGetComponent(out PressFeel _)) PressFeel.On(b, _sounds);
            Found.Clear();
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            Scan(); // a rebuilt card or stop gets its feel within a quarter second (a hierarchy-count check misses like-for-like rebuilds)
        }
    }
}

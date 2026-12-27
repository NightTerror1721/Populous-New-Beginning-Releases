using System.Collections.Generic;
using UnityEngine;

namespace Populous.UI.Hud
{
    /// <summary>
    /// The one answer to "is the pointer over the HUD?" (plan F13 D12) for every input controller: a press there belongs to the
    /// HUD and never reaches the world (for every part). The side panel is the column from the screen's left edge to
    /// <see cref="PanelRight"/>; other parts (message stack, popups, menus) register their rects. Screen points with the origin
    /// bottom-left (Input System). No allocation.
    /// </summary>
    public sealed class UiPointerGate
    {
        private readonly List<RectTransform> _blockers = new List<RectTransform>(16);

        /// <summary>False lets everything through (HUD hidden).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Right edge of the side panel in screen pixels (0 = no panel).</summary>
        public float PanelRight { get; private set; }

        /// <summary>Sets the side panel's right edge.</summary>
        public void SetPanel(float rightEdgePixels) => PanelRight = Mathf.Max(0f, rightEdgePixels);

        /// <summary>Adds a rect that catches the pointer while its GameObject is active (Screen Space Overlay canvas).</summary>
        public void Add(RectTransform blocker)
        {
            if (blocker != null && !_blockers.Contains(blocker))
            {
                _blockers.Add(blocker);
            }
        }

        /// <summary>Removes a rect added by <see cref="Add"/>.</summary>
        public void Remove(RectTransform blocker) => _blockers.Remove(blocker);

        /// <summary>True when <paramref name="screenPoint"/> is over the panel or an active registered part.</summary>
        public bool IsOverHud(Vector2 screenPoint)
        {
            if (!Enabled)
            {
                return false;
            }

            if (screenPoint.x >= 0f && screenPoint.x < PanelRight)
            {
                return true;
            }

            for (int i = _blockers.Count - 1; i >= 0; i--)
            {
                RectTransform blocker = _blockers[i];
                if (blocker == null)
                {
                    _blockers.RemoveAt(i);
                    continue;
                }

                if (blocker.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(blocker, screenPoint, null))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

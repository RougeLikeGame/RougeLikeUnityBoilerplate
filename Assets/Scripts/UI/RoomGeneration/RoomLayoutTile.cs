using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RoomGeneration
{
    /// <summary>
    /// A tile for the room layout map. Each tile represents a room.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(Image))]
    public sealed class RoomLayoutTile : MonoBehaviour
    {
        /// <summary>
        /// All available states of a room tile.
        /// </summary>
        private enum TileState
        {
            Hidden,
            Visible,
            Highlighted
        }

        /// <summary>
        /// The color applied to the tile when it is highlighted.
        /// </summary>
        [field: Header("Tile Settings")]
        [field: SerializeField]
        private Dictionary<TileState, Color> m_stateColors = new();

        /// <summary>
        /// The image of the tile.
        /// </summary>
        private Image m_image => m_imageCache != null ? m_imageCache : (m_imageCache = GetComponent<Image>());
        private Image m_imageCache; //found on first use, so it works even before awake (map made while hidden)

        /// <summary>
        /// The state of the tile.
        /// </summary>
        private TileState m_state;

        /// <summary>
        /// Initializes the tile based on the tile rule.
        /// </summary>
        /// <param name="rule"></param>
        public void Initialize(RoomLayoutTileRule rule)
        {
            if (rule == null) return; //keep the prefab's own sprite if there's no rule
            m_image.sprite = rule.Sprite;
            transform.rotation = Quaternion.Euler(Vector3.forward * rule.Rotation);
        }

        /// <summary>
        /// Highlights the tile, making it more visible on the map.
        /// </summary>
        /// <param name="enabled"></param>
        public void Highlight(bool enabled)
        {
            m_state = enabled ? TileState.Highlighted : TileState.Visible;
            m_image.color = TintColor(m_stateColors.GetValueOrDefault(m_state));
        }

        //a hidden tile becomes visible (dimmed) without being highlighted
        public void Reveal()
        {
            if (m_state != TileState.Hidden) return;
            m_state = TileState.Visible;
            m_image.color = TintColor(m_stateColors.GetValueOrDefault(m_state));
        }

        //an extra colour for special rooms (like the boss). white = none
        private Color m_tint = Color.white;

        public void SetTint(Color tint)
        {
            m_tint = tint;
            m_image.color = TintColor(m_stateColors.GetValueOrDefault(m_state));
        }

        private Color TintColor(Color c) => new Color(c.r * m_tint.r, c.g * m_tint.g, c.b * m_tint.b, c.a);

        private void Awake()
        {
            m_image.color = m_stateColors.GetValueOrDefault(m_state);
        }
    }
}





















/*using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RoomGeneration
{
    /// <summary>
    /// A tile for the room layout map. Each tile represents a room.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(Image))]
    public sealed class RoomLayoutTile : MonoBehaviour
    {
        /// <summary>
        /// All available states of a room tile.
        /// </summary>
        private enum TileState
        {
            Hidden,
            Visible,
            Highlighted
        }

        /// <summary>
        /// The color applied to the tile when it is highlighted.
        /// </summary>
        [field: Header("Tile Settings")]
        [field: SerializeField]
        private Dictionary<TileState, Color> m_stateColors = new();

        /// <summary>
        /// The image of the tile.
        /// </summary>
        private Image m_image;

        /// <summary>
        /// The state of the tile.
        /// </summary>
        private TileState m_state;

        /// <summary>
        /// Initializes the tile based on the tile rule.
        /// </summary>
        /// <param name="rule"></param>
        public void Initialize(RoomLayoutTileRule rule)
        {
            m_image.sprite = rule.Sprite;
            transform.rotation = Quaternion.Euler(Vector3.forward * rule.Rotation);
        }

        /// <summary>
        /// Highlights the tile, making it more visible on the map.
        /// </summary>
        /// <param name="enabled"></param>
        public void Highlight(bool enabled)
        {
            m_state = enabled ? TileState.Highlighted : TileState.Visible;
            m_image.color = m_stateColors.GetValueOrDefault(m_state);
        }

        private void Awake()
        {
            m_image = GetComponent<Image>();
            m_image.color = m_stateColors.GetValueOrDefault(m_state);
        }
    }
}
*/
using UnityEngine;
using UnityEngine.UI;

namespace Game.RoomGeneration
{
    /// <summary>
    /// Tracks a player's transform and visualizes on a room layout map.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [RequireComponent(typeof(RectTransform))]
    public sealed class RoomLayoutPlayerMarker : MonoBehaviour
    {
        /// <summary>
        /// The horizontal scale applied to the player's x position.
        /// </summary>
        [Header("Marker Settings")]
        [SerializeField]
        private int m_xScale = 1;

        /// <summary>
        /// The vertical scale applied to the player's y position.
        /// </summary>
        [SerializeField]
        private int m_yScale = 1;

        /// <summary>
        /// The transform of the player to visualize.
        /// </summary>
        [SerializeField]
        private Transform m_playerTransform;

        /// <summary>
        /// The RectTransform of the marker.
        /// </summary>
        private RectTransform m_rectTransform;

        /// <summary>
        /// Returns the marker's map position.
        /// </summary>
        /// <returns>The marker's map position.</returns>
        public Vector2 GetMapPosition()
        {
            if (m_playerTransform == null) return Vector2.zero; //no player dragged in
            return new(m_playerTransform.position.x * m_xScale, m_playerTransform.position.y * m_yScale);
        }

        //false when no player transform is dragged in
        public bool HasPlayer => m_playerTransform != null;

        private void Start()
        {
            m_rectTransform = GetComponent<RectTransform>();
        }
    }
}














/*using UnityEngine;
using UnityEngine.UI;

namespace Game.RoomGeneration
{
    /// <summary>
    /// Tracks a player's transform and visualizes on a room layout map.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [RequireComponent(typeof(RectTransform))]
    public sealed class RoomLayoutPlayerMarker : MonoBehaviour
    {
        /// <summary>
        /// The horizontal scale applied to the player's x position.
        /// </summary>
        [Header("Marker Settings")]
        [SerializeField]
        private int m_xScale = 1;

        /// <summary>
        /// The vertical scale applied to the player's y position.
        /// </summary>
        [SerializeField]
        private int m_yScale = 1;

        /// <summary>
        /// The transform of the player to visualize.
        /// </summary>
        [SerializeField]
        private Transform m_playerTransform;

        /// <summary>
        /// The RectTransform of the marker.
        /// </summary>
        private RectTransform m_rectTransform;

        /// <summary>
        /// Returns the marker's map position.
        /// </summary>
        /// <returns>The marker's map position.</returns>
        public Vector2 GetMapPosition()
        {
            return new(m_playerTransform.position.x * m_xScale, m_playerTransform.position.y * m_yScale);
        }

        private void Start()
        {
            m_rectTransform = GetComponent<RectTransform>();
        }
    }
}
*/
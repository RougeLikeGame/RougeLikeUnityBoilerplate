using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.RoomGeneration;
using Unity.VisualScripting;


//it connects the level director to the mini=map
public class MiniMapLink : MonoBehaviour
{
    [SerializeField] private LevelDirector director;
    [SerializeField] private RoomLayoutMap map;

    [Header("What it shows")]
    [Tooltip("show the rooms next to the one you are in but dimmed so the doors are known")]
    [SerializeField] private bool revealNeighbours = true;
    [Tooltip("show the whole map for mthe start for testing")]
    [SerializeField] private bool revealAll = false;
    [Tooltip("tint the boss room when you can see it")]
    [SerializeField] private Color bossTint = new Color(1f, 0.45f, 0.4f);
    [Tooltip("tint of the start room")]
    [SerializeField] private Color startTint = new Color(0.55f, 1f, 0.6f);

    [Header("Bigger map")]
    [Tooltip("hold this to make the map bigger ")]
    [SerializeField] private Key holdToEnlarge = Key.Tab;
    [Tooltip("the object scales up ")]
    [SerializeField] private RectTransform enlargeTarget;
    [SerializeField] private float enlargeScale = 2f;

    private static readonly Dictionary<Prims.Cell.WallDirection, Vector2Int> Step = new Dictionary<Prims.Cell.WallDirection, Vector2Int>
    {
        [Prims.Cell.WallDirection.North] = Vector2Int.up,
        [Prims.Cell.WallDirection.South] = Vector2Int.down,
        [Prims.Cell.WallDirection.East] = Vector2Int.right,
        [Prims.Cell.WallDirection.West] = Vector2Int.left,
    };

    private bool built;
    private Vector3 normalScale = Vector3.one;

    private void Awake()
    {
        if (director == null) director = FindFirstObjectByType<LevelDirector>();
        if (map == null) map = FindFirstObjectByType<RoomLayoutMap>();
        if (enlargeTarget == null) enlargeTarget = transform as RectTransform;
        if (enlargeTarget != null) normalScale = enlargeTarget.localScale;
        if (director == null || map == null) Debug.LogWarning("MinimapLink needs drag in the level directot and roomlayoutmap");
    }

    private void OnEnable()
    {
        if (director != null) director.onRoomEntered.AddListener(HandleRoomEntered);
    }

    private void OnDisable()
    {
        if (director != null) director.onRoomEntered.RemoveListener(HandleRoomEntered);
    }

    private void Start()
    {
        //in case the level was build before this started listeing 
        if (!built && director != null && director.CurrentRoom != null)
            HandleRoomEntered(director.CurrentRoom);
    }

    private void Update()
    {
        if (enlargeTarget == null || holdToEnlarge == Key.None || Keyboard.current == null)
            return;
        bool held = Keyboard.current[holdToEnlarge].isPressed;
        enlargeTarget.localScale = held ? normalScale * enlargeScale : normalScale;
    }

    private void HandleRoomEntered(GeneratedRoom room)
    {
        if (room == null || map == null) return;
        if (!built) Build();

        Vector2Int here = room.Cell.Coordinate;
        map.FocusRoom(here);

        if (revealNeighbours)
            foreach (KeyValuePair<Prims.Cell.WallDirection, bool> wall in room.Cell.Walls)
                if (!wall.Value) map.RevealRoom(here + Step[wall.Key]); //false = no walls = a door
    }

    private void Build()
    {
        built = true;
        var cells = new List<Prims.Cell>();
        foreach (GeneratedRoom r in director.Rooms.Values) cells.Add(r.Cell);
        map.GenerateLayout(cells, director.GridSize);

        foreach (GeneratedRoom r in director.Rooms.Values)
        {
            if (r.Kind == RoomKind.Boss) map.TintRoom(r.Cell.Coordinate, bossTint);
            else if (r.Kind == RoomKind.Start) map.TintRoom(r.Cell.Coordinate, startTint);
            if (revealAll) map.RevealRoom(r.Cell.Coordinate);
        }
    }

}

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Game.RoomGeneration;

public class LevelDirector : MonoBehaviour
{
    [Header("Layout")]
    [Tooltip("The maze grid is this many rooms wide and tall.")]
    [SerializeField] private int gridSize = 5;
    [Tooltip("How many rooms in the level, counting the start and boss rooms.")]
    [SerializeField] private int roomCount = 7;
    [Tooltip("Room size in world units (tiles). Every room prefab must be this size.")]
    [SerializeField] private float roomWidth = 17f;
    [SerializeField] private float roomHeight = 11f;

    [Header("Rooms")]
    [Tooltip("Always used for the first room (in the middle).")]
    [SerializeField] private RoomData startRoom;
    [Tooltip("Always used for the room farthest from the start")]
    [SerializeField] private RoomData bossRoom;
    [Tooltip("Every other room is picked from here, using each RoomData's Weight.")]
    [SerializeField] private List<RoomData> rooms = new List<RoomData>();

    [Header("Curses (slowness and heart enemies)")]
    [Tooltip("curse prefabs that can show up in normal rooms (Slowness Enemy, healthEnemy)")]
    [SerializeField] private List<GameObject> cursePrefabs = new List<GameObject>();
    [Tooltip("chance that a normal room gets a curse (0.3 = about 1 in 3 rooms)")]
    [SerializeField, Range(0f, 1f)] private float curseChance = 0.3f;
    [Tooltip("curses stay at least this far from the room's edges")]
    [SerializeField] private float curseEdgeMargin = 3f;

    [Header("Seed")]
    [Tooltip("On = a new layout every run. Off = always use Fixed Seed (good for testing).")]
    [SerializeField] private bool randomSeed = true;
    [SerializeField] private int fixedSeed = 1;

    [Header("Player and camera (drag in)")]
    [SerializeField] private Transform player;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private InputActionAsset inputActions;
    [Tooltip("The main camera..")]
    [SerializeField] private Camera mainCamera;
    [Tooltip("How fast the camera glides to the next room. 0 = snap.")]
    [SerializeField] private float cameraSpeed = 10f;

    [Header("Events")]
    [Tooltip("Called with each room you enter")]
    public UnityEvent<GeneratedRoom> onRoomEntered;
    [Tooltip("Called when a room's enemies are all beaten")]
    public UnityEvent onRoomCleared;

    public int Seed { get; private set; }
    public int GridSize => gridSize; //for the mini-map
    public GeneratedRoom CurrentRoom { get; private set; }
    public IReadOnlyDictionary<Vector2Int, GeneratedRoom> Rooms => roomsByCell;

    private readonly Dictionary<Vector2Int, GeneratedRoom> roomsByCell = new Dictionary<Vector2Int, GeneratedRoom>();
    private GeneratedRoom leavingRoom;
    private Vector3 cameraGoal;
    private float moveCooldown;

    private static readonly Dictionary<Prims.Cell.WallDirection, Vector2Int> Step = new Dictionary<Prims.Cell.WallDirection, Vector2Int>
    {
        [Prims.Cell.WallDirection.North] = Vector2Int.up,
        [Prims.Cell.WallDirection.South] = Vector2Int.down,
        [Prims.Cell.WallDirection.East] = Vector2Int.right,
        [Prims.Cell.WallDirection.West] = Vector2Int.left,
    };

    private void Start()
    {
        if (player == null || startRoom == null || bossRoom == null || rooms.Count == 0)
        {
            Debug.LogError("LevelDirector: drag in the Player, Start Room, Boss Room and at least one room.", this);
            return;
        }
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.transform.IsChildOf(player))
            Debug.LogWarning("LevelDirector: the camera is a child of the player, so it can't move between rooms. Unparent it in this scene.", this);

        Build();
    }

    private void Build()
    {
        Seed = randomSeed ? Environment.TickCount : fixedSeed;
        var rng = new System.Random(Seed);
        Debug.Log($"[Level] seed {Seed}");

        // the maze
        var maze = new Prims(gridSize);
        List<Prims.Cell> cells = maze.Generate(Mathf.Max(2, roomCount), rng);

        //the start is the first cell the boss is the farthest walk away
        Prims.Cell startCell = cells[0];
        Prims.Cell bossCell = Farthest(maze, startCell);

        //pick and place a room for every cell
        var pool = new List<RoomData>(rooms);
        var curseRng = new System.Random(Seed + 1); //own random so curses don't change the layout
        foreach (Prims.Cell cell in cells)
        {
            RoomData data;
            if (cell == startCell) data = startRoom;
            else if (cell == bossCell) data = bossRoom;
            else data = PickRoom(pool, rng);

            GeneratedRoom room = Place(data, cell, cell == startCell ? RoomKind.Start : cell == bossCell ? RoomKind.Boss : RoomKind.Normal);
            if (room != null) roomsByCell[cell.Coordinate] = room;
            if (room != null && cell != startCell && cell != bossCell) MaybeAddCurse(room, curseRng);
        }

        //start in the start room
        GeneratedRoom first = roomsByCell[startCell.Coordinate];
        first.SetActive(true);
        Teleport(first.SpawnPoint);
        CurrentRoom = first;
        cameraGoal = CameraSpot(first);
        if (mainCamera != null) mainCamera.transform.position = cameraGoal;
        first.OnEntered();
        onRoomEntered?.Invoke(first);
    }

    //weighted pick and "generate once" rooms leave the pool after use
    private RoomData PickRoom(List<RoomData> pool, System.Random rng)
    {
        if (pool.Count == 0) pool.AddRange(rooms); //ran out (lots of "once" rooms): start over
        RoomData picked = pool.GetWeightedElement(rng, pool.GetWeightSum());
        if (picked.GenerateOnce) pool.Remove(picked);
        return picked;
    }

    private GeneratedRoom Place(RoomData data, Prims.Cell cell, RoomKind kind)
    {
        if (data == null || data.RoomObject == null)
        {
            Debug.LogError("LevelDirector: a RoomData has no Room Object prefab.", this);
            return null;
        }

        //same spacing formula as the roomgenerator, so layouts match its preview
        float half = gridSize / 2f;
        Vector3 pos = new Vector3(roomWidth / 2f - roomWidth * (half - cell.Coordinate.x),
                                  roomHeight / 2f - roomHeight * (half - cell.Coordinate.y), 0f);

        //the room is made under a switched-off holder, so none of its scripts start yet.
        //that way we can hand them the player before their awake runs.
        var holder = new GameObject($"Room {cell.Coordinate.x},{cell.Coordinate.y} ({data.name})");
        holder.transform.SetParent(transform, false);
        holder.transform.position = pos;
        holder.SetActive(false);

        RoomObject roomObject = Instantiate(data.RoomObject, pos, Quaternion.identity, holder.transform);
        roomObject.Initialize(data, cell); //removes the wall pieces where rooms connect

        GeneratedRoom room = roomObject.GetComponent<GeneratedRoom>();
        if (room == null)
        {
            Debug.LogError($"LevelDirector: room prefab {data.RoomObject.name} needs a GeneratedRoom component.", roomObject);
            return null;
        }

        LinkPlayer(roomObject.gameObject);
        room.Setup(this, holder, cell, kind, roomWidth, roomHeight);
        return room;
    }

    //some normal rooms get one curse. it's made inside the room so it hides with it,
    //and the curse only takes effect while you're in that room
    private void MaybeAddCurse(GeneratedRoom room, System.Random rng)
    {
        if (cursePrefabs == null || cursePrefabs.Count == 0) return;
        if (rng.NextDouble() >= curseChance) return;
        GameObject prefab = cursePrefabs[rng.Next(cursePrefabs.Count)];
        if (prefab == null) return;

        float halfW = Mathf.Max(0f, roomWidth / 2f - curseEdgeMargin);
        float halfH = Mathf.Max(0f, roomHeight / 2f - curseEdgeMargin);
        Vector3 pos = room.Center + new Vector3((float)(rng.NextDouble() * 2 - 1) * halfW, (float)(rng.NextDouble() * 2 - 1) * halfH, 0f);
        Instantiate(prefab, pos, Quaternion.identity, room.transform);
    }

    //called by a doorway when the player walks through it
    public void LeaveRoom(GeneratedRoom from, Prims.Cell.WallDirection side)
    {
        if (moveCooldown > 0f || from != CurrentRoom || from.Locked) return;
        if (!roomsByCell.TryGetValue(from.Cell.Coordinate + Step[side], out GeneratedRoom next)) return;

        moveCooldown = 0.35f;
        leavingRoom = from;
        next.SetActive(true);
        Teleport(next.EntryPoint(Prims.Cell.FlipDirection(side)));

        //curses come with you into the next room, so leaving doesn't get rid of them.
        //only cleansing touch (ability 1) does
        foreach (ShadowBoundEnemy curse in from.GetComponentsInChildren<ShadowBoundEnemy>())
            if (curse.FollowsAcrossRooms) curse.FollowIntoRoom(next.transform, player.position, next.Center);

        CurrentRoom = next;
        cameraGoal = CameraSpot(next);
        if (cameraSpeed <= 0f) FinishMove();

        next.OnEntered();
        onRoomEntered?.Invoke(next);
    }

    //called by a room when its spawner is beaten
    public void RoomCleared(GeneratedRoom room) => onRoomCleared?.Invoke();

    private void LateUpdate()
    {
        if (moveCooldown > 0f) moveCooldown -= Time.unscaledDeltaTime;
        if (mainCamera == null || CurrentRoom == null) return;

        Transform cam = mainCamera.transform;
        if (cameraSpeed > 0f)
            cam.position = Vector3.Lerp(cam.position, cameraGoal, 1f - Mathf.Exp(-cameraSpeed * Time.unscaledDeltaTime));
        if (leavingRoom != null && (cam.position - cameraGoal).sqrMagnitude < 0.01f) FinishMove();
    }

    //the old room switches off once the camera has arrived
    private void FinishMove()
    {
        if (mainCamera != null) mainCamera.transform.position = cameraGoal;
        if (leavingRoom != null && leavingRoom != CurrentRoom) leavingRoom.SetActive(false);
        leavingRoom = null;
    }

    private Vector3 CameraSpot(GeneratedRoom room)
    {
        float z = mainCamera != null ? mainCamera.transform.position.z : -10f;
        Vector3 c = room.Center;
        return new Vector3(c.x, c.y, z);
    }

    private void Teleport(Vector3 to)
    {
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = to;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector2.zero;
#else
            rb.velocity = Vector2.zero;
#endif
        }
        player.position = new Vector3(to.x, to.y, player.position.z);
    }

    //walks the open doorways from the start and returns the room that's the most steps away
    private static Prims.Cell Farthest(Prims maze, Prims.Cell start)
    {
        var dist = new Dictionary<Prims.Cell, int> { [start] = 0 };
        var queue = new Queue<Prims.Cell>();
        queue.Enqueue(start);
        Prims.Cell far = start;
        int size = maze.Grid.GetLength(0);

        while (queue.Count > 0)
        {
            Prims.Cell c = queue.Dequeue();
            if (dist[c] > dist[far]) far = c;
            foreach (var pair in c.Walls)
            {
                if (pair.Value) continue; //wall = no doorway
                Vector2Int n = c.Coordinate + Step[pair.Key];
                if (n.x < 0 || n.y < 0 || n.x >= size || n.y >= size) continue;
                Prims.Cell next = maze.Grid[n.x, n.y];
                if (dist.ContainsKey(next)) continue;
                dist[next] = dist[c] + 1;
                queue.Enqueue(next);
            }
        }
        return far;
    }

    //room prefabs can't drag in the player
    //so this fills every empty player / camera / path grid slot in the room's scripts.
    //it only fills slots that are empty, and it never changes anything else.
    private void LinkPlayer(GameObject root)
    {
        PathGrid roomGrid = root.GetComponentInChildren<PathGrid>(true);

        foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (script == null) continue;
            for (Type t = script.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    bool saved = f.IsPublic || f.GetCustomAttribute<SerializeField>() != null;
                    if (!saved) continue;

                    object value = null;
                    Type ft = f.FieldType;
                    if (ft == typeof(PlayerStats)) value = playerStats;
                    else if (ft == typeof(PlayerMovement)) value = playerMovement;
                    else if (ft == typeof(InputActionAsset)) value = inputActions;
                    else if (ft == typeof(Camera)) value = mainCamera;
                    else if (ft == typeof(PathGrid)) value = roomGrid;
                    else if (ft == typeof(Transform) && f.Name.ToLower().Contains("player")) value = player;
                    if (value == null) continue;

                    var current = f.GetValue(script) as UnityEngine.Object;
                    if (current == null) f.SetValue(script, value);
                }
            }
        }
    }
}

public enum RoomKind { Normal, Start, Boss }














/*using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Game.RoomGeneration;

public class LevelDirector : MonoBehaviour
{
    [Header("Layout")]
    [Tooltip("The maze grid is this many rooms wide and tall.")]
    [SerializeField] private int gridSize = 5;
    [Tooltip("How many rooms in the level, counting the start and boss rooms.")]
    [SerializeField] private int roomCount = 7;
    [Tooltip("Room size in world units (tiles). Every room prefab must be this size.")]
    [SerializeField] private float roomWidth = 17f;
    [SerializeField] private float roomHeight = 11f;

    [Header("Rooms")]
    [Tooltip("Always used for the first room (in the middle).")]
    [SerializeField] private RoomData startRoom;
    [Tooltip("Always used for the room farthest from the start")]
    [SerializeField] private RoomData bossRoom;
    [Tooltip("Every other room is picked from here, using each RoomData's Weight.")]
    [SerializeField] private List<RoomData> rooms = new List<RoomData>();

    [Header("Seed")]
    [Tooltip("On = a new layout every run. Off = always use Fixed Seed (good for testing).")]
    [SerializeField] private bool randomSeed = true;
    [SerializeField] private int fixedSeed = 1;

    [Header("Player and camera (drag in)")]
    [SerializeField] private Transform player;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private InputActionAsset inputActions;
    [Tooltip("The main camera..")]
    [SerializeField] private Camera mainCamera;
    [Tooltip("How fast the camera glides to the next room. 0 = snap.")]
    [SerializeField] private float cameraSpeed = 10f;

    [Header("Events")]
    [Tooltip("Called with each room you enter")]
    public UnityEvent<GeneratedRoom> onRoomEntered;
    [Tooltip("Called when a room's enemies are all beaten")]
    public UnityEvent onRoomCleared;

    public int Seed { get; private set; }
    public GeneratedRoom CurrentRoom { get; private set; }
    public IReadOnlyDictionary<Vector2Int, GeneratedRoom> Rooms => roomsByCell;

    private readonly Dictionary<Vector2Int, GeneratedRoom> roomsByCell = new Dictionary<Vector2Int, GeneratedRoom>();
    private GeneratedRoom leavingRoom;
    private Vector3 cameraGoal;
    private float moveCooldown;

    private static readonly Dictionary<Prims.Cell.WallDirection, Vector2Int> Step = new Dictionary<Prims.Cell.WallDirection, Vector2Int>
    {
        [Prims.Cell.WallDirection.North] = Vector2Int.up,
        [Prims.Cell.WallDirection.South] = Vector2Int.down,
        [Prims.Cell.WallDirection.East] = Vector2Int.right,
        [Prims.Cell.WallDirection.West] = Vector2Int.left,
    };

    private void Start()
    {
        if (player == null || startRoom == null || bossRoom == null || rooms.Count == 0)
        {
            Debug.LogError("LevelDirector: drag in the Player, Start Room, Boss Room and at least one room.", this);
            return;
        }
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.transform.IsChildOf(player))
            Debug.LogWarning("LevelDirector: the camera is a child of the player, so it can't move between rooms. Unparent it in this scene.", this);

        Build();
    }

    private void Build()
    {
        Seed = randomSeed ? Environment.TickCount : fixedSeed;
        var rng = new System.Random(Seed);
        Debug.Log($"[Level] seed {Seed}");

        // the maze
        var maze = new Prims(gridSize);
        List<Prims.Cell> cells = maze.Generate(Mathf.Max(2, roomCount), rng);

        //the start is the first cell the boss is the farthest walk away
        Prims.Cell startCell = cells[0];
        Prims.Cell bossCell = Farthest(maze, startCell);

        //pick and place a room for every cell
        var pool = new List<RoomData>(rooms);
        foreach (Prims.Cell cell in cells)
        {
            RoomData data;
            if (cell == startCell) data = startRoom;
            else if (cell == bossCell) data = bossRoom;
            else data = PickRoom(pool, rng);

            GeneratedRoom room = Place(data, cell, cell == startCell ? RoomKind.Start : cell == bossCell ? RoomKind.Boss : RoomKind.Normal);
            if (room != null) roomsByCell[cell.Coordinate] = room;
        }

        //start in the start room
        GeneratedRoom first = roomsByCell[startCell.Coordinate];
        first.SetActive(true);
        Teleport(first.SpawnPoint);
        CurrentRoom = first;
        cameraGoal = CameraSpot(first);
        if (mainCamera != null) mainCamera.transform.position = cameraGoal;
        first.OnEntered();
        onRoomEntered?.Invoke(first);
    }

    //weighted pick and "generate once" rooms leave the pool after use
    private RoomData PickRoom(List<RoomData> pool, System.Random rng)
    {
        if (pool.Count == 0) pool.AddRange(rooms); //ran out (lots of "once" rooms): start over
        RoomData picked = pool.GetWeightedElement(rng, pool.GetWeightSum());
        if (picked.GenerateOnce) pool.Remove(picked);
        return picked;
    }

    private GeneratedRoom Place(RoomData data, Prims.Cell cell, RoomKind kind)
    {
        if (data == null || data.RoomObject == null)
        {
            Debug.LogError("LevelDirector: a RoomData has no Room Object prefab.", this);
            return null;
        }

        //same spacing formula as the roomgenerator, so layouts match its preview
        float half = gridSize / 2f;
        Vector3 pos = new Vector3(roomWidth / 2f - roomWidth * (half - cell.Coordinate.x),
                                  roomHeight / 2f - roomHeight * (half - cell.Coordinate.y), 0f);

        //the room is made under a switched-off holder, so none of its scripts start yet.
        //that way we can hand them the player before their awake runs.
        var holder = new GameObject($"Room {cell.Coordinate.x},{cell.Coordinate.y} ({data.name})");
        holder.transform.SetParent(transform, false);
        holder.transform.position = pos;
        holder.SetActive(false);

        RoomObject roomObject = Instantiate(data.RoomObject, pos, Quaternion.identity, holder.transform);
        roomObject.Initialize(cell); //removes the wall pieces where rooms connect

        GeneratedRoom room = roomObject.GetComponent<GeneratedRoom>();
        if (room == null)
        {
            Debug.LogError($"LevelDirector: room prefab {data.RoomObject.name} needs a GeneratedRoom component.", roomObject);
            return null;
        }

        LinkPlayer(roomObject.gameObject);
        room.Setup(this, holder, cell, kind, roomWidth, roomHeight);
        return room;
    }

    //called by a doorway when the player walks through it
    public void LeaveRoom(GeneratedRoom from, Prims.Cell.WallDirection side)
    {
        if (moveCooldown > 0f || from != CurrentRoom || from.Locked) return;
        if (!roomsByCell.TryGetValue(from.Cell.Coordinate + Step[side], out GeneratedRoom next)) return;

        moveCooldown = 0.35f;
        leavingRoom = from;
        next.SetActive(true);
        Teleport(next.EntryPoint(Prims.Cell.FlipDirection(side)));
        CurrentRoom = next;
        cameraGoal = CameraSpot(next);
        if (cameraSpeed <= 0f) FinishMove();

        next.OnEntered();
        onRoomEntered?.Invoke(next);
    }

    //called by a room when its spawner is beaten
    public void RoomCleared(GeneratedRoom room) => onRoomCleared?.Invoke();

    private void LateUpdate()
    {
        if (moveCooldown > 0f) moveCooldown -= Time.unscaledDeltaTime;
        if (mainCamera == null || CurrentRoom == null) return;

        Transform cam = mainCamera.transform;
        if (cameraSpeed > 0f)
            cam.position = Vector3.Lerp(cam.position, cameraGoal, 1f - Mathf.Exp(-cameraSpeed * Time.unscaledDeltaTime));
        if (leavingRoom != null && (cam.position - cameraGoal).sqrMagnitude < 0.01f) FinishMove();
    }

    //the old room switches off once the camera has arrived
    private void FinishMove()
    {
        if (mainCamera != null) mainCamera.transform.position = cameraGoal;
        if (leavingRoom != null && leavingRoom != CurrentRoom) leavingRoom.SetActive(false);
        leavingRoom = null;
    }

    private Vector3 CameraSpot(GeneratedRoom room)
    {
        float z = mainCamera != null ? mainCamera.transform.position.z : -10f;
        Vector3 c = room.Center;
        return new Vector3(c.x, c.y, z);
    }

    private void Teleport(Vector3 to)
    {
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = to;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector2.zero;
#else
            rb.velocity = Vector2.zero;
#endif
        }
        player.position = new Vector3(to.x, to.y, player.position.z);
    }

    //walks the open doorways from the start and returns the room that's the most steps away
    private static Prims.Cell Farthest(Prims maze, Prims.Cell start)
    {
        var dist = new Dictionary<Prims.Cell, int> { [start] = 0 };
        var queue = new Queue<Prims.Cell>();
        queue.Enqueue(start);
        Prims.Cell far = start;
        int size = maze.Grid.GetLength(0);

        while (queue.Count > 0)
        {
            Prims.Cell c = queue.Dequeue();
            if (dist[c] > dist[far]) far = c;
            foreach (var pair in c.Walls)
            {
                if (pair.Value) continue; //wall = no doorway
                Vector2Int n = c.Coordinate + Step[pair.Key];
                if (n.x < 0 || n.y < 0 || n.x >= size || n.y >= size) continue;
                Prims.Cell next = maze.Grid[n.x, n.y];
                if (dist.ContainsKey(next)) continue;
                dist[next] = dist[c] + 1;
                queue.Enqueue(next);
            }
        }
        return far;
    }

    //room prefabs can't drag in the player
    //so this fills every empty player / camera / path grid slot in the room's scripts.
    //it only fills slots that are empty, and it never changes anything else.
    private void LinkPlayer(GameObject root)
    {
        PathGrid roomGrid = root.GetComponentInChildren<PathGrid>(true);

        foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (script == null) continue;
            for (Type t = script.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    bool saved = f.IsPublic || f.GetCustomAttribute<SerializeField>() != null;
                    if (!saved) continue;

                    object value = null;
                    Type ft = f.FieldType;
                    if (ft == typeof(PlayerStats)) value = playerStats;
                    else if (ft == typeof(PlayerMovement)) value = playerMovement;
                    else if (ft == typeof(InputActionAsset)) value = inputActions;
                    else if (ft == typeof(Camera)) value = mainCamera;
                    else if (ft == typeof(PathGrid)) value = roomGrid;
                    else if (ft == typeof(Transform) && f.Name.ToLower().Contains("player")) value = player;
                    if (value == null) continue;

                    var current = f.GetValue(script) as UnityEngine.Object;
                    if (current == null) f.SetValue(script, value);
                }
            }
        }
    }
}

public enum RoomKind { Normal, Start, Boss }
*/
using UnityEngine;
using Game.RoomGeneration;

//it goes on every room prefab
public class GeneratedRoom : MonoBehaviour
{
    [Header("Room parts")]
    [Tooltip("this rooms spawer and set its Start mode to manual")]
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("where the palyer stands when this is the start room")]
    [SerializeField] private Transform spawnPoint;
    [Header("doors")]
    [Tooltip("closed dorr objects that show and are blocking whlie the room is locked")]
    [SerializeField] private GameObject northBlocker;
    [SerializeField] private GameObject southBlocker;
    [SerializeField] private GameObject eastBlocker;
    [SerializeField] private GameObject westBlocker;
    [Tooltip("the trigger in each doorway ")]
    [SerializeField] private RoomDoorway northDoorway;
    [SerializeField] private RoomDoorway southDoorway;
    [SerializeField] private RoomDoorway eastDoorway;
    [SerializeField] private RoomDoorway westDoorway;
    [Header("Entry")]
    [Tooltip("how far inside the room the player appears from each wall")]
    [SerializeField] private float insetTop = 3f;
    [SerializeField] private float insetBottom = 2f;
    [SerializeField] private float insetSides = 2f;

    public Prims.Cell Cell { get; private set; }
    public RoomKind Kind { get; private set; }
    public bool Visited { get; private set; }
    public bool Cleared => spawner == null || spawner.Cleared;
    public bool Locked => spawner != null && spawner.Running && !spawner.Cleared;
    public Vector3 Center => transform.position;
    public Vector3 SpawnPoint => spawnPoint != null ? spawnPoint.position : transform.position;

    private LevelDirector director;
    private GameObject holder;
    private float halfW, halfH;
    private bool wasLocked;

    public void Setup(LevelDirector owner, GameObject roomHolder, Prims.Cell cell, RoomKind kind, float width, float height)
    {
        director = owner;
        holder = roomHolder;
        Cell = cell;
        halfW = width / 2f;
        halfH = height / 2f;

        //doorways only exist where the maze connected two rooms
        SetupSide(Prims.Cell.WallDirection.North, northDoorway, northBlocker);
        SetupSide(Prims.Cell.WallDirection.South, southDoorway, southBlocker);
        SetupSide(Prims.Cell.WallDirection.East, eastDoorway, eastBlocker);
        SetupSide(Prims.Cell.WallDirection.West, westDoorway, westBlocker);
        ShowBlockers(false);

        if (spawner != null) spawner.onAllCleared.AddListener(HandleCleared);
    }

    private void SetupSide(Prims.Cell.WallDirection side, RoomDoorway doorway, GameObject blocker)
    {
        bool open = !Cell.Walls[side];
        if(doorway != null)
        {
            doorway.Setup(this, side);
            doorway.gameObject.SetActive(open);
        }
        if (blocker != null && !open) Destroy(blocker); //a wall is already there

    }

    public void SetActive(bool on) => holder.SetActive(on);

    public void OnEntered()
    {
        if (Visited) return;
        Visited = true;
        if (spawner != null && !spawner.Cleared) spawner.StartSpawning();
    }

    private void Update()
    {
        bool locked = Locked;
        if (locked != wasLocked) ShowBlockers(locked);
        wasLocked = locked;
    }

    private void HandleCleared()
    {
        ShowBlockers(false);
        if (director != null) director.RoomCleared(this);
    }

    private void ShowBlockers(bool on)
    {
        if (northBlocker != null) northBlocker.SetActive(on);
        if (southBlocker != null) southBlocker.SetActive(on);
        if (eastBlocker != null) eastBlocker.SetActive(on);
        if (westBlocker != null) westBlocker.SetActive(on);
    }

    //it is where the player appears when coming in through this side
    public Vector3 EntryPoint(Prims.Cell.WallDirection side)
    {
        Vector3 c = transform.position;
        switch (side)
        {
            case Prims.Cell.WallDirection.North: return c + new Vector3(0f, halfH - insetTop, 0f);
            case Prims.Cell.WallDirection.South: return c + new Vector3(0f, -halfH + insetBottom, 0f);
            case Prims.Cell.WallDirection.East: return c + new Vector3(halfW = insetSides, 0f, 0f);
            default: return c + new Vector3(-halfW + insetSides, 0f, 0f);
        }
    }

    //it is a doorway was walked into 
    public void UseDoorway(Prims.Cell.WallDirection side)
    {
        if (director != null) director.LeaveRoom(this, side);
    }

    private void OnDrawGizmosSelected()
    {
        //it shows the entry points so that it can ve ckede that they are on the floor
        Gizmos.color = Color.cyan;
        float hw = halfW > 0f ? halfW : 8.5f, hh = halfH > 0f ? halfH : 5.5f;
        Vector3 c = transform.position;
        Gizmos.DrawWireSphere(c + new Vector3(0f, hh - insetTop, 0f), 0.3f);
        Gizmos.DrawWireSphere(c + new Vector3(0f, -hh + insetBottom, 0f), 0.3f);
        Gizmos.DrawWireSphere(c + new Vector3(hw - insetSides, 0f, 0f), 0.3f);
        Gizmos.DrawWireSphere(c + new Vector3(-hw + insetSides, 0f, 0f), 0.3f);
        Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
        Gizmos.DrawWireCube(c, new Vector3(hw * 2f, hh * 2f, 0f));

    }

}

using UnityEngine;
using Game.RoomGeneration;

//it is a trigger in a rooms doryway that the player walks into it and they go to the room on that side
[RequireComponent(typeof(Collider2D))]
public class RoomDoorway : MonoBehaviour
{
    private GeneratedRoom room;
    private Prims.Cell.WallDirection side;

    public void Setup(GeneratedRoom owner, Prims.Cell.WallDirection whichSide)
    {
        room = owner;
        side = whichSide;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (room == null || other.GetComponentInParent<PlayerStats>() == null) return;
        room.UseDoorway(side);
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}

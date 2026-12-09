using UnityEngine;

public class ShadowBoundEnemy : MonoBehaviour
{
    //shadow-bound curses now drift after the player instead of sitting still.
    //they stay near where they spawned (the leash) so they don't float out of their room.
    [Header("Follow the player")]
    [SerializeField] protected bool followPlayer = true;
    [Tooltip("how fast it drifts toward the player")]
    [SerializeField] protected float followSpeed = 1.2f;
    [Tooltip("it stops this close to the player, so it hovers next to them instead of on top")]
    [SerializeField] protected float keepDistance = 1.3f;
    [Tooltip("it never goes further than this from where it spawned")]
    [SerializeField] protected float leashRadius = 6f;
    [Tooltip("small up and down float so it feels alive")]
    [SerializeField] protected float bobHeight = 0.12f;
    [SerializeField] protected float bobSpeed = 2.5f;
    [Tooltip("on = it comes with you through doors, so only cleansing touch gets rid of it")]
    [SerializeField] protected bool followAcrossRooms = true;

    private Transform followTarget;
    private Vector3 home;
    private Vector3 drift; //position without the bob
    private bool homeSet;
    private float bobOffset;

    public virtual void Die()
    {

    }

    //true once it's been cleansed and is fading out
    public virtual bool IsCleansed => false;

    public bool FollowsAcrossRooms => followAcrossRooms && !IsCleansed;

    //moves it into the room you just walked into, a little way in from the door
    public void FollowIntoRoom(Transform room, Vector3 playerPosition, Vector3 roomCenter)
    {
        transform.SetParent(room, true);
        Vector3 inward = roomCenter - playerPosition;
        inward.z = 0f;
        Vector3 at = playerPosition + (inward.sqrMagnitude > 0.01f ? inward.normalized * 1.5f : Vector3.zero);
        at.z = transform.position.z;
        transform.position = at;
        home = new Vector3(roomCenter.x, roomCenter.y, at.z); //the leash is now around this room's middle
        drift = at;
        homeSet = true;
    }

    protected void FollowPlayer(Component player, bool dying)
    {
        if (!homeSet)
        {
            home = transform.position;
            drift = home;
            homeSet = true;
            bobOffset = Random.value * 10f;
        }
        if (!followPlayer || dying || player == null) return;
        if (followTarget == null) followTarget = player.transform;

        Vector3 target = followTarget.position;
        Vector3 toTarget = target - drift;
        toTarget.z = 0f;

        if (toTarget.magnitude > keepDistance)
            drift += toTarget.normalized * followSpeed * Time.deltaTime;

        //stay on the leash
        Vector3 fromHome = drift - home;
        if (fromHome.magnitude > leashRadius) drift = home + fromHome.normalized * leashRadius;

        float bob = Mathf.Sin(Time.time * bobSpeed + bobOffset) * bobHeight;
        transform.position = drift + Vector3.up * bob;
    }
}

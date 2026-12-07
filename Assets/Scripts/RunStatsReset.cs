using UnityEngine;
//it is put on any objectin the main menu scne so that every new run starts at 0 
public class RunStatsReset : MonoBehaviour
{
    private void Awake()
    {
        RunStats.Reset();
        Blessings.Reset(); //new run, no blessings. the levels don't need reset run on start ticked anymore
    }
}

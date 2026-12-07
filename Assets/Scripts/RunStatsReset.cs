using UnityEngine;
//it is put on any objectin the main menu scne so that every new run starts at 0 
public class RunStatsReset : MonoBehaviour
{
    private void Awake() => RunStats.Reset();
}

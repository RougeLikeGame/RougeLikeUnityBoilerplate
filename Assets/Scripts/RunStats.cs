using UnityEngine;

//it couts for the whole run like th etutorial, gmae, and bosss so that the ending screen can show
//them and its static so that the numbers that when a new scene loads 

public static class RunStats // : MonoBehaviour
{
    public static int Calmed; //eniems calemd whith hold e
    public static int Killed; //eniemes that the player killed 
    public static int Comforted; //lost soulds comforated 
    public static float StartTime; //when the run stated 
    public static float Seconds => UnityEngine.Time.time - StartTime;

    //the player's light, saved when they leave a scene so the next scene (and a retry) starts with it
    public static bool HasLight;
    public static float Light;

    public static void SaveLight(PlayerStats stats)
    {
        if (stats == null) return;
        HasLight = true;
        Light = stats.StateMeter;
    }

    public static void Reset()
    {
        StartTime = UnityEngine.Time.time;
        HasLight = false;
        Light = 0f;
        Calmed = 0;
        Killed = 0;
        Comforted = 0;
    }
}

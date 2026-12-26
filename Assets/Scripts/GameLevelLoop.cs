using UnityEngine;

public class GameLevelLoop : MonoBehaviour
{
    [SerializeField] private int Target;
    [SerializeField] private int NowPonts;
    private void OnEnable()
    {
        GameClock.DayEnded += EndDay;
        Customer.Left += ClientLeft;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    void EndDay()
    {
        PlayerInputLock.Instance.Lock();
        foreach (var p in FindObjectsByType<TimeEvent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            p.DeactivateImmediate();
            Destroy(p);
        }

        if (Target <= NowPonts)
            FindAnyObjectByType<LightController>().ChangeColor(Color.green);
        else FindAnyObjectByType<LightController>().ChangeColor(Color.darkRed);
    }

    void ClientLeft(bool isHappy)
    {
        if (isHappy) NowPonts += 1;
    }
}

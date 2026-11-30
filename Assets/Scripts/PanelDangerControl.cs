using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PanelDangerControl : MonoBehaviour
{
    public GameObject panel;

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Chiusura pannello
    public void CloseDangerPanel()
    {
        panel.SetActive(false);

    }

}

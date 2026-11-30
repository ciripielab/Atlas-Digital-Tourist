using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PanelPOIControll : MonoBehaviour
{
    public GameObject panel;
    public Transform content;

    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Chiusura pannello
    public void ClosePanelPOI()
    {
        panel.SetActive(false);
        
    }


    // Rimuove i Button multimedia da content 
    public void RemoveMultimediaBtns()
    {
        foreach (Transform child in content)
        {
            Destroy(child.gameObject); // Distruggi ogni pulsante nel contenitore
        }
    }

}

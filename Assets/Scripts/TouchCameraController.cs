using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TouchCameraController : MonoBehaviour
{
    public float touchSensitivity = 0.1f;  // Sensibilità per il tocco
    public float minXRotation = -90f;      // Limite inferiore di rotazione sull'asse X (guardare in basso)
    public float maxXRotation = 90f;       // Limite superiore di rotazione sull'asse X (guardare in alto)

    private float xRotation = 0f;          // Rotazione attuale sull'asse X
    private float yRotation = 0f;          // Rotazione attuale sull'asse Y
    

    // Start is called before the first frame update
    void Start()
    {
        // Memorizza la rotazione iniziale della camera
        xRotation = transform.localRotation.eulerAngles.x;
        yRotation = transform.localRotation.eulerAngles.y;
    }

    // Update is called once per frame
    void Update()
    {
        if ( Input.touchCount > 0 )
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Moved)
            {
                // Leggi i movimenti sul touch screen
                float touchX = touch.deltaPosition.x * touchSensitivity;
                float touchY = touch.deltaPosition.y * touchSensitivity;

                // Aggiorna la rotazione sull'asse Y (destra/sinistra)
                yRotation += touchX;

                // Aggiorna la rotazione sull'asse X (alto/basso)
                xRotation -= touchY;  // Invertiamo perché movimenti verso il basso dovrebbero guardare in basso
                xRotation = Mathf.Clamp(xRotation, minXRotation, maxXRotation);  // Limita la rotazione in alto/basso

                // Applica la rotazione alla camera
                transform.localRotation = Quaternion.Euler(xRotation, yRotation, 0f);
            }
        }

    }
}

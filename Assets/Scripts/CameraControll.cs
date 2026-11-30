using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraControll : MonoBehaviour
{

    public float rotationSpeed = 2.0f;

    // Sensibilità del touch
    //public float touchSensitivity = 0.2f;


    // Variabili per il touch
    //private float xRotation = 0f;
    //private float yRotation = 0f;


    // Start is called before the first frame update
    void Start()
    {
    }

    


    // Update is called once per frame
    void Update()
    {
        // Controlla se il tasto sinistro del mouse è premuto
        if (Input.GetMouseButton(0))  // 0 è il tasto sinistro del mouse
        {
            float h = rotationSpeed * Input.GetAxis("Mouse X");
            float v = rotationSpeed * Input.GetAxis("Mouse Y");

            transform.Rotate(-v, h, 0);
        }

        

        // Rotazione con il touch (controllo aggiuntivo)
        /*
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Moved)
            {
                float touchX = touch.deltaPosition.x * touchSensitivity;
                float touchY = touch.deltaPosition.y * touchSensitivity;

                yRotation += touchX;
                xRotation -= touchY;
                xRotation = Mathf.Clamp(xRotation, -90f, 90f); // Limiti di rotazione

                // Aggiungi la rotazione basata sul touch alla rotazione esistente
                transform.localRotation *= Quaternion.Euler(xRotation, yRotation, 0f);
            }
        }
        */
    }

}


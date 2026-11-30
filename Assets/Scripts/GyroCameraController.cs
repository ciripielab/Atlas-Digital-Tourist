using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GyroCameraController : MonoBehaviour
{
    private bool gyroEnabled;
    private Gyroscope gyro;

    // Variabile per la correzione della rotazione (se necessario)
    private Quaternion rotFix;

    // Variabile per memorizzare la rotazione di partenza della camera
    private Quaternion initialRotation;


    // Start is called before the first frame update
    void Start()
    {
        // Abilita il giroscopio se disponibile
        gyroEnabled = EnableGyro();

        // Memorizza la rotazione iniziale della camera (se serve una correzione)
        initialRotation = transform.rotation;
        // Applica una rotazione di 90 gradi sull'asse X
        Quaternion rotation90DegreesX = Quaternion.Euler(90f, 0f, 0f);
        initialRotation *= rotation90DegreesX;


        // Corregge l'orientamento iniziale del giroscopio (regola a seconda del dispositivo)
        rotFix = new Quaternion(0, 0, 1, 0);  // Serve per correggere l'orientamento dello schermo su dispositivi mobili
        //rotFix = Quaternion.Euler(90f, 0f, 0f);
    }


    bool EnableGyro()
    {
        // Verifica se il giroscopio è supportato
        if (SystemInfo.supportsGyroscope)
        {
            gyro = Input.gyro;
            gyro.enabled = true;
            return true;
        }
        return false;
    }



    // Update is called once per frame
    void Update()
    {
        if (gyroEnabled)
        {
            // Usa la rotazione del giroscopio per controllare la camera
            // Correggi l'orientamento iniziale con 'rotFix' per adattarlo a Unity
            transform.localRotation = initialRotation * gyro.attitude * rotFix;
        }

    }
}

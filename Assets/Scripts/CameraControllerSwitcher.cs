using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CameraControllerSwitcher : MonoBehaviour
{
    // Riferimento ai componenti della camera
    private GyroCameraController gyroController;
    private TouchCameraController touchController;

    // Riferimento ai pulsanti UI
    public Button activateGyroButton;  // Pulsante per attivare il giroscopio
    public Button activateTouchButton; // Pulsante per attivare il touch screen

    // Colori per il pulsante attivo e inattivo
    public Color activeColor = Color.green;    // Colore per il pulsante attivo
    public Color inactiveColor = Color.white;  // Colore per il pulsante inattivo


    // Start is called before the first frame update
    void Start()
    {
        // Ottieni i riferimenti ai componenti
        gyroController = GetComponent<GyroCameraController>();
        touchController = GetComponent<TouchCameraController>();

        // Collega le funzioni ai pulsanti
        activateGyroButton.onClick.AddListener(ActivateGyro);
        activateTouchButton.onClick.AddListener(ActivateTouch);

        // Imposta una modalità iniziale (ad esempio, attiva il touch e disabilita il giroscopio)
        ActivateGyro();

    }

    void ActivateGyro()
    {
        // Abilita il controllo giroscopio e disabilita il controllo touch
        gyroController.enabled = true;
        touchController.enabled = false;

        activateGyroButton.GetComponent<Image>().color = activeColor;
        activateTouchButton.GetComponent<Image>().color = inactiveColor;
    }

    void ActivateTouch()
    {
        // Abilita il controllo touch e disabilita il controllo giroscopio
        gyroController.enabled = false;
        touchController.enabled = true;

        activateGyroButton.GetComponent<Image>().color = inactiveColor;
        activateTouchButton.GetComponent<Image>().color = activeColor;

    }

}

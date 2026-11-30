using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//using ZXing;
//using ZXing.QrCode;


public class QRCodeScanner : MonoBehaviour
{
    private WebCamTexture webcamTexture;
    //private IBarcodeReader barcodeReader;

    // Start is called before the first frame update
    void Start()
    {
        // Inizializza la lettura della fotocamera
        webcamTexture = new WebCamTexture();
        webcamTexture.Play();

        // Inizializza il lettore di QRCode
        //barcodeReader = new BarcodeReader();

    }

    // Update is called once per frame
    void Update()
    {
        // Controlla se la fotocamera è attiva
        if (webcamTexture != null && webcamTexture.isPlaying)
        {
            // Scansiona il frame corrente
            // ScanQRCode();
            Debug.Log("--- La WebCam è attiva ---");
        }
        else
        {
            Debug.Log("--- La WebCam è attiva ---");
        }


    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GPSLocationSimulator : MonoBehaviour
{
    public float destinationLatitudine;
    public float destinationLongitudine;

    public float distanceThreshold = 60f; // Soglia minima di movimento (50 metri)

    private string googleAPIKey;
    private bool gpsInitialized = false;
    private Vector2 lastPosition = Vector2.zero; // Memorizza l'ultima posizione nota

    // Start is called before the first frame update
    void Start()
    {
        // Recupera la Google API Key dal Key Manager
        googleAPIKey = OnlineMapsKeyManager.GoogleMaps();
        if (string.IsNullOrEmpty(googleAPIKey))
        {
            Debug.LogWarning("Please specify Google API Key");
            return;
        }

        // Aggiungi un marker sulla mappa per indicare la destinazione
        // Crea il marker
        OnlineMapsMarker marker = OnlineMapsMarkerManager.CreateItem( destinationLongitudine, destinationLatitudine, "Destination");
        marker.scale = 2f;

        // Inizia ad aspettare che il GPS sia pronto
        StartCoroutine(WaitForGPS());

    }


    private IEnumerator WaitForGPS()
    {
        // Attendi fino a quando il GPS restituisce una posizione diversa da (0, 0)
        while (OnlineMapsLocationService.instance.position == Vector2.zero)
        {
            Debug.Log("In attesa che il GPS fornisca una posizione valida...");
            yield return new WaitForSeconds(1); // Attende 1 secondo prima di controllare di nuovo
        }

        gpsInitialized = true;
        Debug.Log("GPS inizializzato. Posizione corrente: " + OnlineMapsLocationService.instance.position);

        // Ora che il GPS è pronto, avvia il primo calcolo del percorso
        RequestRoute();
    }


    private void RequestRoute()
    {
        if (!gpsInitialized)
        {
            Debug.LogError("GPS non è stato inizializzato correttamente.");
            return;
        }

        // Ottieni la posizione corrente simulata dal GPS Emulator
        Vector2 currentPosition = OnlineMapsLocationService.instance.position;
        Vector2 destination = new Vector2( destinationLongitudine, destinationLatitudine);

        // Crea la richiesta per ottenere il percorso con Google Directions API
        OnlineMapsGoogleDirections request = new OnlineMapsGoogleDirections(googleAPIKey, currentPosition, destination);
        request.requestParams.mode = OnlineMapsGoogleDirections.Mode.bicycling;

        request.OnComplete += OnRouteCalculated;
        request.Send();

    }


    private void OnRouteCalculated(string response)
    {
        // Ottieni il risultato del percorso dalla risposta di Google Directions
        OnlineMapsGoogleDirectionsResult result = OnlineMapsGoogleDirections.GetResult(response);

        if (result != null && result.routes.Length > 0)
        {
            // Rimuovi eventuali percorsi precedenti dalla mappa
            OnlineMapsDrawingElementManager.RemoveAllItems();


            // Get the first route
            OnlineMapsGoogleDirectionsResult.Route route = result.routes[0];

            // Draw route on the map
            OnlineMapsDrawingLine line = new OnlineMapsDrawingLine(route.overview_polyline, Color.red, 3);
            OnlineMaps.instance.drawingElementManager.Add(line);


            // Visualizza la distanza e il tempo stimato
            float routeDistance = result.routes[0].legs[0].distance.value / 1000f; // Distanza in km
            float routeDuration = result.routes[0].legs[0].duration.value / 60f; // Durata in minuti

            Debug.Log($"Distanza del percorso: {routeDistance} km, Tempo stimato: {routeDuration} minuti");
        }
        else
        {
            Debug.LogError("Non è stato possibile calcolare il percorso.");
        }
    }


    // Funzione per calcolare la distanza in metri tra due punti geografici (latitudine/longitudine)
    private float GetDistanceInMeters(Vector2 pos1, Vector2 pos2)
    {
        var R = 6371000f; // Raggio della Terra in metri
        var lat1 = pos1.y * Mathf.Deg2Rad;
        var lat2 = pos2.y * Mathf.Deg2Rad;
        var deltaLat = (pos2.y - pos1.y) * Mathf.Deg2Rad;
        var deltaLon = (pos2.x - pos1.x) * Mathf.Deg2Rad;

        var a = Mathf.Sin(deltaLat / 2) * Mathf.Sin(deltaLat / 2) +
                Mathf.Cos(lat1) * Mathf.Cos(lat2) *
                Mathf.Sin(deltaLon / 2) * Mathf.Sin(deltaLon / 2);

        var c = 2 * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1 - a));
        var distance = R * c; // Distanza in metri

        return distance;
    }


    // Update is called once per frame
    void Update()
    {

        if (gpsInitialized)
        {
            // Ottieni la posizione corrente
            Vector2 currentPosition = OnlineMapsLocationService.instance.position;

            // Calcola la distanza dall'ultima posizione registrata
            float distance = GetDistanceInMeters(currentPosition, lastPosition);

            // Se la distanza supera la soglia minima, ricalcola il percorso
            if (distance > distanceThreshold)
            {
                Debug.Log("Posizione cambiata di più di 60 metri. Ricalcolo del percorso... " + distance );
                lastPosition = currentPosition; // Aggiorna l'ultima posizione registrata
                RequestRoute(); // Ricalcola il percorso
            }
        }

        // Ottieni la posizione simulata dal GPS Emulator
        //Vector2 simulatedPosition = OnlineMapsLocationService.instance.position;

        // Stampa la posizione simulata nella console di Unity
        //Debug.Log("--- Posizione simulata: Latitudine " + simulatedPosition.y + ", Longitudine " + simulatedPosition.x);

    }
}

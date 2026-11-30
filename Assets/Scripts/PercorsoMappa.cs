using System.Linq;
using UnityEngine;
using System.Collections;
using TMPro;
using InfinityCode.OnlineMapsExamples;
using System.Collections.Generic;
using UnityEngine.Networking;


public class PercorsoMappa : MonoBehaviour
{
    /// <summary>
    /// Reference to the map. If not specified, the current instance will be used.
    /// </summary>
    public OnlineMaps map;

    /// <summary>
    /// Open Route Service API Key
    /// </summary>
    public string openRouteServiceKey;

    public TMP_Text distanzaPercorso;
    public TMP_Text durataPercorso;

    public Color colorLine;

    private float distanza = 0f;
    private float durata = 0f;


    // Modello per la risposta JSON di ORS
    [System.Serializable]
    public class ORSResponse
    {
        public Feature[] features;
    }

    [System.Serializable]
    public class Feature
    {
        public Geometry geometry;
    }

    [System.Serializable]
    public class Geometry
    {
        public double[][] coordinates;
    }




    private void Start()
    {
        
        if (map == null) map = OnlineMaps.instance;

        if (string.IsNullOrEmpty(openRouteServiceKey))
        {
            Debug.LogWarning("Please specify OpenRouteService API Key");
            return;
        }


        StartCoroutine(TracciaPercorso());

    }


    IEnumerator TracciaPercorso()
    {
        yield return new WaitUntil( () => VariabiliGlobali.isSorted );

        Vector2 origin = new Vector2();                    
        Vector2 destination = new Vector2();

        string urlORS;
        
        
        for (int i = 0; i <VariabiliGlobali.numeroPOI-1; i++)
        {

            origin.Set(VariabiliGlobali.poiList.AtlasPOIs[i].longitudine, VariabiliGlobali.poiList.AtlasPOIs[i].latitudine);
            destination.Set(VariabiliGlobali.poiList.AtlasPOIs[i+1].longitudine, VariabiliGlobali.poiList.AtlasPOIs[i+1].latitudine);

            // Costruisce la URL per ORS
            urlORS = $"https://api.openrouteservice.org/v2/directions/cycling-regular?api_key={openRouteServiceKey}&start={origin.x},{origin.y}&end={destination.x},{destination.y}";
            Debug.Log("url OpenRouteService "+urlORS);

            // Invia la richiesta
            StartCoroutine( SendORSRequest(urlORS, origin, destination));


            // Metodo con le API di google maps
            /*
            OnlineMapsGoogleDirections request = new OnlineMapsGoogleDirections(googleAPIKey, origin, destination);
            request.requestParams.mode = OnlineMapsGoogleDirections.Mode.bicycling;

            request.OnComplete += OnGoogleDirectionsComplete;
            request.Send();
            */
        }

    }


    private IEnumerator SendORSRequest(string url, Vector2 origin, Vector2 destination)
    {
        UnityWebRequest request = UnityWebRequest.Get(url);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Debug.Log($"ORS Response for {origin} -> {destination}: {request.downloadHandler.text}");
            OnOpenRouteServiceComplete(request.downloadHandler.text, origin, destination);
        }
        else
        {
            Debug.LogError($"Errore nella richiesta: {request.error}");
        }
    }


    private void OnOpenRouteServiceComplete(string jsonResponse, Vector2 origin, Vector2 destination)
    {
        // Estrazione delle coordinate del percorso dalla risposta JSON
        List<Vector2> routeCoordinates = ParseRouteFromResponse(jsonResponse);

        if (routeCoordinates != null && routeCoordinates.Count > 0)
        {
            // Disegno del percorso sulla mappa
            DrawRoute(routeCoordinates);
        }
        else
        {
            Debug.LogError($"Nessun percorso trovato tra {origin} e {destination}");
        }
    }


    private List<Vector2> ParseRouteFromResponse(string jsonResponse)
    {
        List<Vector2> coordinates = new List<Vector2>();

        // Parsing del JSON
        var response = JsonUtility.FromJson<ORSResponse>(jsonResponse);
        if (response != null && response.features.Length > 0)
        {
            var geometry = response.features[0].geometry.coordinates;

            foreach (var coord in geometry)
            {
                // Le coordinate in ORS sono in formato [longitudine, latitudine]
                coordinates.Add(new Vector2((float)coord[0], (float)coord[1]));
            }
        }

        return coordinates;
    }


    private void DrawRoute(List<Vector2> routeCoordinates)
    {
        // Disegna il percorso sulla mappa usando Online Maps
        OnlineMapsDrawingLine routeLine = new OnlineMapsDrawingLine(routeCoordinates, Color.green, 3);
        OnlineMapsDrawingElementManager.AddItem(routeLine);
    }




    /// <summary>
    /// This method is called when the response from Google Directions API is received
    /// </summary>
    /// <param name="response">Response from Google Direction API</param>
    private void OnGoogleDirectionsComplete(string response)
    {
        //Debug.Log("------- RISULTATO: "+response);

        // Try load result
        OnlineMapsGoogleDirectionsResult result = OnlineMapsGoogleDirections.GetResult(response);
        if (result == null || result.routes.Length == 0) return;

        // Get the first route
        OnlineMapsGoogleDirectionsResult.Route route = result.routes[0];

        // Draw route on the map
        OnlineMapsDrawingLine line = new OnlineMapsDrawingLine( route.overview_polyline, colorLine, 3);
        map.drawingElementManager.Add(line);

        // Calculate the distance
        int distance = route.legs.Sum(l => l.distance.value); // meters

        // Calculate the duration
        int duration = route.legs.Sum(l => l.duration.value); // seconds

        // Log distane and duration
        distanza = distanza + (distance / 1000f);
        durata = durata + (duration / 60f);

        Debug.Log("Distance: " + distance + " meters, or " + distanza.ToString("F2") + " km");

        distanzaPercorso.text = distanza.ToString("F2")+" Km";
        durataPercorso.text = durata.ToString("F1")+" min";

        //Debug.Log("Distance: " + distance + " meters, or " + distanza.ToString("F2") + " km");
        //Debug.Log("Duration: " + duration + " sec, or " + durata.ToString("F1") + " min, or " + (duration / 3600f).ToString("F1") + " hours");

    }
}


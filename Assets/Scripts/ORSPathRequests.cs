using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using System.Globalization;
using Newtonsoft.Json;

using static OnlineMapsOpenRouteServiceGeocodingResult;
using static OnlineMapsOpenRouteServiceDirectionResult;
using TMPro;


public class ORSPathRequests : MonoBehaviour
{

    public string orsApiKey; // Sostituisci con la tua chiave API di ORS
    public OnlineMaps map;

    public TMP_Text distanzaPercorso;
    public TMP_Text durataPercorso;

    public Color colorLine;

    private float distanza = 0f;
    private float durata = 0f;


    // Modello per la risposta JSON di ORS
    [System.Serializable]
    public class ORSResponse
    {
        public string type;
        public List<Feature> features;
    }

    [System.Serializable]
    public class Feature
    {
        public string type;
        public Properties properties;
        public Geometry geometry;
    }


    [System.Serializable]
    public class Properties
    {
        public List<Segment> segments;
        public Summary summary;
        public List<int> way_points;
    }

    [System.Serializable]
    public class Segment
    {
        public double distance;
        public double duration;
        public List<Step> steps;
    }

    [System.Serializable]
    public class Step
    {
        public double distance;
        public double duration;
        public int type;
        public string instruction;
        public string name;
        public List<int> way_points;
    }

    [System.Serializable]
    public class Summary
    {
        public double distance;
        public double duration;
    }

    [System.Serializable]
    public class Geometry
    {
        public string type; // "LineString"
        public List<List<double>> coordinates;  // public double[][] coordinates;
    }




    // Start is called before the first frame update
    void Start()
    {
        if (map == null) map = OnlineMaps.instance;

        if (string.IsNullOrEmpty(orsApiKey))
        {
            Debug.LogWarning("Please specify OpenRouteService API Key");
            return;
        }

        CalculateRoutes();

    }

    
    public void CalculateRoutes()
    {
        StartCoroutine(SendRequestsForPOIs());
    }


    private IEnumerator SendRequestsForPOIs()
    {
        yield return new WaitUntil(() => VariabiliGlobali.isSorted);


        // Prova su due POI ----------------------------------------------------------------------

        for (int i = 0; i < VariabiliGlobali.numeroPOI - 1; i++)
        {
            Vector2 origin = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i].latitudine
            );

            Vector2 destination = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i+1].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i+1].latitudine
            );

            string url = string.Format(
                    CultureInfo.InvariantCulture,
                    "https://api.openrouteservice.org/v2/directions/cycling-regular?api_key={0}&start={1},{2}&end={3},{4}",
                    orsApiKey,
                    origin.x, origin.y,
                    destination.x, destination.y
                );

            StartCoroutine(SendORSRequest(url, origin, destination));

        }

        // --------------------------------------------------------------------------------------




        /*
        for (int i = 0; i < VariabiliGlobali.numeroPOI - 1; i++)
        {
            Vector2 origin = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i].latitudine
            );

            Vector2 destination = new Vector2(
                VariabiliGlobali.poiList.AtlasPOIs[i + 1].longitudine,
                VariabiliGlobali.poiList.AtlasPOIs[i + 1].latitudine
            );

            // Costruisci la URL per ORS
            string url = string.Format(
                CultureInfo.InvariantCulture,
                "https://api.openrouteservice.org/v2/directions/cycling-regular?api_key={0}&start={1},{2}&end={3},{4}", 
                orsApiKey, 
                origin.x, origin.y, 
                destination.x, destination.y
            );


            // Invia la richiesta
            StartCoroutine(SendORSRequest(url, origin, destination));
        }
        */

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

        //Debug.Log($"JSON Response: {jsonResponse}");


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


    public List<Vector2> ParseRouteFromResponse(string jsonResponse)
    {
        if (string.IsNullOrEmpty(jsonResponse))
        {
            Debug.LogError("La risposta JSON è vuota o nulla.");
            return null;
        }

        //List<Vector2> coordinates = new List<Vector2>();

        try
        {

            // Usa Newtonsoft.Json per deserializzare la risposta
            ORSResponse response = JsonConvert.DeserializeObject<ORSResponse>(jsonResponse);

            // // Controlla che ci siano feature valide
            if (response == null || response.features == null || response.features.Count == 0)
            {
                Debug.LogError("Nessuna feature trovata nella risposta JSON.");
                return null;
            }


            // Accede alla geometria
            Geometry geometry = response.features[0].geometry;
            if (geometry == null || geometry.coordinates == null || geometry.coordinates.Count == 0)
            {
                Debug.LogError("Geometry o coordinates è null o vuoto.");
                return null;
            }


            // Calculate the distance
            float distance = (float)response.features[0].properties.segments[0].distance;
            float duration = (float)response.features[0].properties.segments[0].duration;

            distanza = distanza + (distance / 1000f);
            durata = durata + (duration / 60f);


            // Converte le coordinate in una lista di Vector2
            List<Vector2> routeCoordinates = new List<Vector2>();
            foreach (var coord in geometry.coordinates)
            {
                if (coord.Count == 2) // Assicurati che ci siano latitudine e longitudine
                {
                    routeCoordinates.Add(new Vector2((float)coord[0], (float)coord[1]));
                }
            }

            Debug.Log($"Trovate {routeCoordinates.Count} coordinate lungo il percorso.");
            return routeCoordinates;

        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Errore durante il parsing della risposta JSON: {ex.Message}");
            return null;
        }

    }


    private void DrawRoute(List<Vector2> routeCoordinates)
    {
        if (routeCoordinates == null || routeCoordinates.Count == 0)
        {
            Debug.LogError("Nessun percorso da disegnare.");
            return;
        }

        // Disegna il percorso sulla mappa
        OnlineMapsDrawingLine routeLine = new OnlineMapsDrawingLine(routeCoordinates, colorLine, 3);
        OnlineMapsDrawingElementManager.AddItem(routeLine);

        Debug.Log("Percorso disegnato con successo sulla mappa.");

        distanzaPercorso.text = distanza.ToString("F2") + " Km";
        durataPercorso.text = durata.ToString("F1") + " min";
    }

    
}

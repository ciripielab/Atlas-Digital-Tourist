using Unity.VisualScripting;
using UnityEngine;


public class GpsMarker : MonoBehaviour
{
     public OnlineMapsMarkerManager markerManager;
     public int markerIndex;
     public float velocita = 0.0000001f; // Velocità di movimento del marker
     public double initialLatitude; // Latitudine iniziale
     public double initialLongitude; // Longitudine iniziale
     
     private OnlineMapsMarker marker;

     void Start()
     {
        initialLatitude = 40f;
        initialLongitude = 12f;
        markerIndex = 0;
        marker = markerManager.items[markerIndex];
        marker.position = new Vector2((float)initialLongitude, (float)initialLatitude);
        OnlineMaps.instance.position = new Vector2((float)initialLongitude, (float)initialLatitude);
        AddMarker();
     }

     void Update()
     {
         double newLatitude = marker.position.y + velocita;
         double newLongitude = marker.position.x + velocita;

         marker.position = new Vector2((float)newLongitude, (float)newLatitude);

         OnlineMaps.instance.Redraw();
         OnlineMaps.instance.position = new Vector2((float)newLongitude, (float)newLatitude);

         markerManager = OnlineMaps.instance.GetComponent<OnlineMapsMarkerManager>();
     }

     private void AddMarker()
     {
        OnlineMapsMarker marker2 = new OnlineMapsMarker();
        markerManager.items.Add(marker2);
        marker2.position = new Vector2((float)12, (float)40);

        OnlineMapsMarker marker3 = new OnlineMapsMarker();
        markerManager.items.Add(marker3);
        marker3.position = new Vector2((float)16, (float)44);
     }
}


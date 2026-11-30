using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class AtlasPOI {

    // POI

    public string id;

    public string nome;

    public float latitudine;

    public float longitudine;

    public int ordine;

    public string anteprimaPOI;

    public string anteprimaURL;

    public string icona;

    public bool is_danger;

    public string descrizione;

    // Multimedia
    public int nMultimedia;
    public AtlasMultimediaPOIList multimediapoiList;


}

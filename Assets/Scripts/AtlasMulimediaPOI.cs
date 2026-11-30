using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class AtlasMultimediaPOI {

    public string id;

    // Multimedia

    public string nomemedia;

    public string tipologia;

    public string pathmedia;

    public string descrizione;

    public string testo;

}


[System.Serializable]
public class AtlasMultimediaPOIList
{

    public List<AtlasMultimediaPOI> AtlasMultimediaPOIs; // = new List<UserInfo>();

    public AtlasMultimediaPOIList()
    {
        AtlasMultimediaPOIs = new List<AtlasMultimediaPOI>();
    }
}

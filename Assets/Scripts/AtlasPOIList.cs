using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[System.Serializable]
public class AtlasPOIList {

    public List<AtlasPOI> AtlasPOIs; // = new List<UserInfo>();

    public AtlasPOIList()
    {
        AtlasPOIs = new List<AtlasPOI>();
    }
}

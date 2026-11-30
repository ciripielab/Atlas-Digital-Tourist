using JetBrains.Annotations;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Intro : MonoBehaviour
{
    private Image intro1;
    private Image intro2;
    private Button btnChiudi;
    private Button btnAvanti;
    private Button btnIndietro;
    private Button btnOk;
    private 

    void Start()
    {
        intro1 = GameObject.Find("Intro1").GetComponent<Image>();
        intro2 = GameObject.Find("Intro2").GetComponent<Image>();
        btnChiudi = GameObject.Find("BtnChiudi").GetComponent<Button>();
        btnAvanti = GameObject.Find("BtnAvanti").GetComponent<Button>();
        btnIndietro = GameObject.Find("BtnIndietro").GetComponent<Button>();
        btnOk = GameObject.Find("BtnOk").GetComponent<Button>();

        intro1.enabled = true;
        intro2.enabled = false;
        btnChiudi.enabled = true;
        btnAvanti.enabled = true;
        btnOk.enabled = false;
        btnIndietro.enabled = false;
        intro1.raycastTarget = false;
        intro2.raycastTarget = false;
    }

    private void Update()
    {
        if (VariabiliGlobali.intro == true)
        {
            Destroy(intro1.gameObject);
            Destroy(intro2.gameObject);
            Destroy(btnChiudi.gameObject);
            Destroy(btnAvanti.gameObject);
            Destroy(btnIndietro.gameObject);
            Destroy(btnOk.gameObject);
        }
    }

    public void Chiudi()
    {
        VariabiliGlobali.intro = true;
        Destroy(intro1.gameObject);
        Destroy(intro2.gameObject);
        Destroy(btnChiudi.gameObject);
        Destroy(btnAvanti.gameObject);
        Destroy(btnIndietro.gameObject);
        Destroy(btnOk.gameObject);
    }

    public void Avanti()
    {
        intro1.enabled = false;
        intro2.enabled = true;
        btnOk.enabled = true;
        btnIndietro.enabled = true;
        btnAvanti.enabled = false;
    }

    public void Indietro()
    {
        intro1.enabled = true;
        intro2.enabled = false;
        btnOk.enabled = false;
        btnIndietro.enabled = false;
        btnAvanti.enabled = true;
    }

    public void Ok()
    {
        VariabiliGlobali.intro = true;
        Destroy(intro1.gameObject);
        Destroy(intro2.gameObject);
        Destroy(btnChiudi.gameObject);
        Destroy(btnAvanti.gameObject);
        Destroy(btnIndietro.gameObject);
        Destroy(btnOk.gameObject);
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class LogIn : MonoBehaviour
{
    private string login = "https://atlas.dyrecta.com/api/api-login/";
    private string LoginUsername;
    private string LoginPassword;
    private string percorsi = "https://atlas.dyrecta.com/api/lista_percorsi/";
    private TMP_InputField username;
    private TMP_InputField password;
    private TextMeshProUGUI erroreTxt;
    private Button accedi;
    private Button registrati;
    public List<Sprite> spritesInpField;

    private void Start()
    {
        username = GameObject.Find("InputFieldID").GetComponent<TMP_InputField>();
        password = GameObject.Find("InputFieldPassw").GetComponent<TMP_InputField>();
        accedi = GameObject.Find("Accedi").GetComponent<Button>();
        registrati = GameObject.Find("Registrati").GetComponent<Button>();
        spritesInpField.Add(Resources.Load<Sprite>("TextBox"));
        spritesInpField.Add(Resources.Load<Sprite>("LoginError"));
        spritesInpField.Add(Resources.Load<Sprite>("LoginOk"));
        erroreTxt = GameObject.Find("ErroreText").GetComponent<TextMeshProUGUI>();

        Color invisibile = erroreTxt.color;
        Color visibile = erroreTxt.color;
        invisibile.a = 0f;
        visibile.a = 1f;

        if (VariabiliGlobali.erroreLogin == true)
        {
            username.image.sprite = spritesInpField[1];
            password.image.sprite = spritesInpField[1];
            erroreTxt.color = visibile;
        }
        else
        {
            username.image.sprite = spritesInpField[0];
            password.image.sprite = spritesInpField[0];
            erroreTxt.color = invisibile;
        }
    }

    private void Update()
    {
        Color invisibile = erroreTxt.color;
        Color visibile = erroreTxt.color;
        invisibile.a = 0f;
        visibile.a = 1f;

        if (VariabiliGlobali.erroreLogin == true)
        {
            erroreTxt.color = visibile;
        }
        else
        {
            erroreTxt.color = invisibile;
        }

        string internetOff = "Internet assente";

        // Controlla lo stato della connessione Internet
        NetworkReachability reachability = Application.internetReachability;

        // Verifica lo stato della connessione
        if (reachability == NetworkReachability.NotReachable)
        {
            erroreTxt.color = visibile;
            erroreTxt.text = internetOff;
            accedi.interactable = false;
            registrati.interactable = false;
        }
        else if (reachability == NetworkReachability.ReachableViaCarrierDataNetwork ||
                 reachability == NetworkReachability.ReachableViaLocalAreaNetwork)
        {
            accedi.interactable= true;
            registrati.interactable= true;
            erroreTxt.text = "Username o Password errati";
        }
    }

    public void ClickAccedi()
    {
        LoginUsername = username.text;
        LoginPassword = password.text;
        StartCoroutine(Login());
    }

    IEnumerator Login()
    {
        WWWForm form = new WWWForm();
        form.AddField("username", LoginUsername);
        form.AddField("password", LoginPassword);

        using (UnityWebRequest www = UnityWebRequest.Post(login, form))
        {

            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                VariabiliGlobali.erroreLogin = true;
                SceneManager.LoadScene("LogIn");
            }
            else
            {
                VariabiliGlobali.erroreLogin = false;
                username.image.sprite = spritesInpField[2];
                password.image.sprite = spritesInpField[2];
                Debug.Log("LOGIN effettuato con successo");
                //Debug.Log("Richiesta dal server: " + www.downloadHandler.text);
            }

            string stringaJsonLogin = www.downloadHandler.text;
            JsonReturn jsonLogin = JsonUtility.FromJson<JsonReturn>(stringaJsonLogin);
            VariabiliGlobali.token = jsonLogin.token;
            VariabiliGlobali.refresh = jsonLogin.refresh;
            VariabiliGlobali.PK = jsonLogin.pk;
        }

        UnityWebRequest richiesta = UnityWebRequest.Get(percorsi);
        richiesta.SetRequestHeader("Authorization", "Bearer " + VariabiliGlobali.token);

        yield return richiesta.SendWebRequest();

        if (richiesta.result == UnityWebRequest.Result.ConnectionError ||
            richiesta.result == UnityWebRequest.Result.ProtocolError)
        {
            Debug.LogError("Errore richeista: " + richiesta.error);
        }
        else
        {
            SceneManager.LoadScene("Percorsi");
            Invoke("ErrorNull", 2f);
        }


        /*
        string richiestaPercorsi = richiesta.downloadHandler.text;
        RichiestaJson richiestaJson = JsonUtility.FromJson<RichiestaJson>(richiestaPercorsi);
        */

        VariabiliGlobali.jsonPercorsi = richiesta.downloadHandler.text;
        /*
        VariabiliGlobali.id = richiestaJson.id;
        VariabiliGlobali.nome = richiestaJson.nome;
        VariabiliGlobali.descrizione = richiestaJson.descrizione;
        VariabiliGlobali.testo = richiestaJson.testo;
        */

        string jsonfile = richiesta.downloadHandler.text;
        //Debug.Log("- Richiesta Percorsi: " + jsonfile);

        Dati dati = JsonUtility.FromJson<Dati>(jsonfile);

        int numeroID = dati.data.Count;
        //Debug.Log("numero totale id: " + numeroID);
        VariabiliGlobali.numeroPercorsi = numeroID;


        /*
        foreach (RichiestaJson percc in dati.data)
        {
            Debug.Log("--- Percorso nome: " + percc.nome);
        }
        */

    }

    [System.Serializable]
    public class Dati
    {
        public List<RichiestaJson> data;
    }

    [System.Serializable]
    public class JsonReturn
    {
        public string refresh;
        public string token;
        public string last_login;
        public int pk;
    }

    [System.Serializable]
    public class RichiestaJson
    {
        public int id;
        public string nome;
        public string descrizione;
        public string testo;
    }

    public void ClickRegistrati()
    {
        Application.OpenURL("https://atlas.dyrecta.com/utenti/logout/");
    }

    public void ErrorNull()
    {
        SceneManager.LoadScene("LogIn");
    }
}

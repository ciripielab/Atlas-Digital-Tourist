using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadSceneLogin : MonoBehaviour
{
    private Animation logoAnimation;


    private void Start()
    {
        logoAnimation = GameObject.Find("Logo").GetComponent<Animation>();
        logoAnimation.Play();
    }

    private void Update()
    {
        if (!logoAnimation.isPlaying)
        {
            SceneManager.LoadScene("LogIn");
        }
    }
}

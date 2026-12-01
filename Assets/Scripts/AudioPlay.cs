
using UnityEngine;

public class CharacterAudio : MonoBehaviour
{
    public AudioSource audioSource;
    public AudioClip empurrao;

    public void PlayEmpurrao()
    {
        audioSource.PlayOneShot(empurrao);
    }
}

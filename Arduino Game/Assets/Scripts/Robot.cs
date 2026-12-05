using UnityEngine;

public class Robot : MonoBehaviour
{
    [SerializeField] private GameObject particle;

    public void Die()
    {
        Instantiate(particle, transform.position, transform.rotation);
        CarSceneManager.Instance.UpdateKillsText();
        Destroy(gameObject);
    }
}

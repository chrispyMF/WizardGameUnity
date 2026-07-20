using UnityEngine;
using UnityEngine.Serialization;

public class CamFollowPlayer : MonoBehaviour
{
    private GameObject player;

    public float CameraOffsetY = 2;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
    }

    // Update is called once per frame
    void LateUpdate()
    {
        transform.position = new Vector3(player.transform.position.x, 
            player.transform.position.y + CameraOffsetY, 
            player.transform.position.z);
    }
}

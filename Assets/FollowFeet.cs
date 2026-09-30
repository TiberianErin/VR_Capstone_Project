using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FollowFeet : MonoBehaviour
{
    private float playerHeight = 0f;
    [Range(-1.0f, 0.0f)]
    public float heightMult = -0.4f;
    private Transform skull;
    private Transform feet;
    private string feetName = "LocoballTrack";

    // Start is called before the first frame update
    void Start()
    {
        skull = transform;
        feet = skull.parent.Find(feetName);
        if(playerHeight == 0f){playerHeight = Mathf.Abs(feet.position.y - skull.position.y);}
    }

    // Update is called once per frame
    void Update()
    {
        transform.position = Vector3.Lerp(transform.position,new Vector3(feet.position.x, feet.position.y + (playerHeight*heightMult), feet.position.z),10f*Time.deltaTime);
    }
}

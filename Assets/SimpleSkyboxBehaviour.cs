using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleSkyboxBehaviour : MonoBehaviour
{
    public Quaternion rotationOffsets;
    private Camera mainCamera;
    // Start is called before the first frame update
    void Start()
    {
        mainCamera = Camera.main;
    }

    // LateUpdate is called once per frame, after the frame is over.
    void LateUpdate()
    {
        if (mainCamera != null)
        {
            transform.position = mainCamera.transform.position;
            transform.rotation = mainCamera.transform.rotation * rotationOffsets;
        }
    }
}

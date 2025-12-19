using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ReceiveData : MonoBehaviour
{

    private Requester _helloRequester;

    private void Start()
    {
        _helloRequester = new Requester();
        _helloRequester.Start();
    }

    private void OnDestroy()
    {
        _helloRequester.Stop();
    }
}

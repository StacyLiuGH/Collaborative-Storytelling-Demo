using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GlobalControl : MonoBehaviour
{
	public static GlobalControl Instance;

	public bool isReplay;
    public long startTime;
    public long endTime;
    
    private void Awake()
    {
    	if (Instance==null)
    	{
    		DontDestroyOnLoad(gameObject);
    		Instance = this;
    	}
    	else{
    		Destroy(gameObject);
    	}
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PrefabStatus : MonoBehaviour
{
	public bool isLoaded = false;
	public bool isRotateData = false;

	public void set_Loaded()
	{
		isLoaded = true;
	}
    
}

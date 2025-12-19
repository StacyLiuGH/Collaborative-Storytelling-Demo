using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadGame : MonoBehaviour
{
	public GameObject welcomePanel;
	public GameObject selectPanel;
	public GameObject tutorialPanel;
	bool isReplay = false;

	public void Start()
    {
    	//isReplay = GlobalControl.Instance.isReplay;
    	if (isReplay){
    		welcomePanel.gameObject.SetActive(false);
    		selectPanel.SetActive(true);
    	}
        else{
        	selectPanel.gameObject.SetActive(false);
        }
    }

	public void ToSelectPanel()
	{
		welcomePanel.gameObject.SetActive(false);
		tutorialPanel.gameObject.SetActive(false);
		selectPanel.SetActive(true);
	}

	public void ToWelcomePanel()
	{
		selectPanel.gameObject.SetActive(false);
		tutorialPanel.gameObject.SetActive(false);
		welcomePanel.SetActive(true);
	}

	public void ToTutorialPanel()
	{
		selectPanel.gameObject.SetActive(false);
		welcomePanel.gameObject.SetActive(false);
		tutorialPanel.SetActive(true);
	}

	int setScene = 1;

	public void SetBeachScene()
	{
		setScene = 1;
	}
	public void SetFarmScene()
	{
		setScene = 2;
	}
	public void SetSpaceScene()
	{
		setScene = 3;
	}
	public void LoadingGame()
	{
		if(setScene!=0){
			SceneManager.LoadScene(setScene);
		}
		else{
			//prompt: choose a scene first
		}
	}
	public void ReplayScene()
	{
		if(setScene!=0){
			SceneManager.LoadScene(setScene+3);
		}
		else{
			//prompt: record a story first
		}
	}
}

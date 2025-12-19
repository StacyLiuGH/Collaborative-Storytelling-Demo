using System;
//using Microsoft.VisualBasic.FileIO;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Program : MonoBehaviour
{
	public void Start()
	{
		string tmppath = Application.dataPath + "/Resources/CSV";
		Dictionary<int, ArrayList> data = Get_Data(tmppath, (long)1653598134980, (long)1653598027979);

		int value = 9;
		int frame_key = 0;
	}
	

	public static Dictionary<int, ArrayList> Get_Data(string path, long end_time, long start_time)
	{	
		int fCount = Directory.GetFiles(path, "*.csv", System.IO.SearchOption.AllDirectories).Length;
		string temp_path = "Server_" + fCount.ToString() + ".csv";
		string myUri = path + "/" + temp_path;
		Debug.Log(myUri);
		ArrayList overallresults = new ArrayList();

		string[] lines = System.IO.File.ReadAllLines(myUri);
		foreach (string line in lines)
		{
			string[] columns = line.Split(',');
			string tmp_v = columns[0];
			double timestamp = double.Parse(tmp_v);
			if (timestamp > end_time)
			{
				break;
			}
			if (timestamp >= start_time)
			{
				overallresults.Add(columns);
			}
		}

		Dictionary<int, ArrayList> newdata = new Dictionary<int, ArrayList>();
		int count = 0;    //?
		double current_time = (double)start_time;
		while (overallresults.Count > 0)
		{
			string[] row_v = (string[])overallresults[0];
			string tmp_key = row_v[1];
			double tmp_time = double.Parse(row_v[0]);

			double tmp_current_time = current_time + (count * 20);
			if (tmp_time <= tmp_current_time+20 && tmp_time >= tmp_current_time)
			{
				if(!newdata.ContainsKey(count))
				{
					newdata.Add(count,new ArrayList());
				}
				newdata[count].Add(row_v);
				//Debug.Log(count+":"+row_v[0]+"," +row_v[1]+","+row_v[2]+","+row_v[3]+","+row_v[4]+","+row_v[5]+","+row_v[6]+","+row_v[7]);
				overallresults.RemoveAt(0);
			}
			else
			{
				count += 1;
			}
		}
		return newdata;
	}

	public void update()
	{
		/*
		//if()
		var timestamp = newdata[frame_key][0];
		var ID = newdata[frame_key][1];

		var PX = (float)newdata[frame_key][2];
		var PY = (float)newdata[frame_key][3];
		var PZ = (float)newdata[frame_key][4];

		var RX = (float)newdata[frame_key][5];
		var RY = (float)newdata[frame_key][6];
		var RZ = (float)newdata[frame_key][7];

		frame_key += 1;
		*/
	}

}

public class Figurines
{
	public string Name { get; set; }
	public ArrayList Locations { get; set; }
}

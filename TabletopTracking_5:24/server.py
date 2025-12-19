#
#   Hello World server in Python
#   Binds REP socket to tcp://*:5555
#   Expects b"Hello" from client, replies with b"World"
#
import numpy as np
import cv2
import cv2.aruco as aruco
import glob
import json
from time import time
import zmq
from datetime import datetime
import csv
import os,os.path
import math
from scipy.spatial.transform import Rotation as R
import pandas as pd
import sys

# real time aruco detection structure
# index = 0
# arr = []
# while True:
#     cap = cv2.VideoCapture(index)
#     if not cap.read()[0]:
#         break
#     else:
#         arr.append(index)
#     cap.release()
#     index += 1

def get_fileCount(path):
    number = 0
    for root,dirname,filenames in os.walk(path): 
       for filename in filenames:  
            if os.path.splitext(filename)[1]=='.csv':
                number += 1
    return number

def get_center(dimensions_array):
    x_index = 0
    y_index = 0
    for x in dimensions_array:
        x_index += x[0]
        y_index += x[1]
    x_index = x_index/4
    y_index = y_index/4
    return [x_index,y_index]

def get_scale(item_value,Bound1,Bound2,Bound3,Bound4,NewMax,NewMin):
    OldMin = min([Bound1,Bound2,Bound3,Bound4])
    OldMax = max([Bound1,Bound2,Bound3,Bound4])

    NewValue = (((item_value - OldMin) * (NewMax - NewMin)) / (OldMax - OldMin)) + NewMin
    return NewValue

def get_scale(item_value,OldMin,OldMax,NewMax,NewMin):
    NewValue = (((item_value - OldMin) * (NewMax - NewMin)) / (OldMax - OldMin)) + NewMin
    return NewValue

def write_csv(id,array,timestamp):
    write_id = id + '_file.csv'
    write_id = os.path.join('DataStorage',write_id)
    new_array = [str(timestamp)]
    for x in array:
        new_array.append(x)
    file = open(write_id,'a')
    file.write(new_array)
    file.write('\n')
    file.close()

def write_frame(frame,write_screen):
    datetime_object = datetime.now()
    timestamp = datetime.timestamp(datetime_object)
    file = open(r"DataStorage\Timestamp_Video.csv",'a')
    file.write(str(timestamp))
    file.write('\n')
    file.close()
    write_screen.write(frame)

directory_location = os.path.abspath(os.path.join(os.getcwd(),"../Assets/Resources/CSV"))
file_count = get_fileCount(directory_location)+1
write_csv_location = os.path.join(directory_location,"Server_"+str(file_count)+".csv")


cap = cv2.VideoCapture(0)

if not cap.isOpened():
    raise IOError("Cannot open webcam")

cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1920)
cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 1080)
####---------------------- CALIBRATION ---------------------------
# termination criteria for the iterative algorithm
criteria = (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 30, 0.001)

# prepare object points, like (0,0,0), (1,0,0), (2,0,0) ....,(6,5,0)
# checkerboard of size (7 x 6) is used
objp = np.zeros((6*9,3), np.float32)
objp[:,:2] = np.mgrid[0:9,0:6].T.reshape(-1,2)

# arrays to store object points and image points from all the images.
objpoints = [] # 3d point in real world space
imgpoints = [] # 2d points in image plane.

# iterating through all calibration images
# in the folder
#images = glob.glob('calib_images/Neal01/*.jpg')     
#images = glob.glob('calib_images/LabFinal/*.jpg')      
images = glob.glob('calib_images/BGC/*.jpg')  

# imgTest = cv2.imread('calib_images/Lab02/01.jpg')
# if imgTest is None:
#     print("Image not found or unable to open.")
# else:
#     print("Image found.")

for fname in images:
    img = cv2.imread(fname)
    
    # print(fname)
    gray = cv2.cvtColor(img,cv2.COLOR_RGB2GRAY)
    # find the chess board (calibration pattern) corners
    ret, corners = cv2.findChessboardCorners(gray, (9,6),None)
    
    # if calibration pattern is found, add object points,
    # image points (after refining them)
    if ret == True:
        objp = objp.reshape(-1,1,3)
        # Refine the corners of the detected corners
        corners2 = cv2.cornerSubPix(gray,corners,(11,11),(-1,-1),criteria)
        imgpoints.append(corners2)
        objpoints.append(objp[0:corners2.shape[0]])

        # Draw and display the corners
        img = cv2.drawChessboardCorners(img, (9,6), corners2,ret)

ret, mtx, dist, rvecs, tvecs = cv2.calibrateCamera(objpoints, imgpoints, gray.shape[::-1],None,None)

context = zmq.Context()
socket = context.socket(zmq.PUB)
socket.bind("tcp://127.0.0.1:5000")

# context = zmq.Context()
# socket = context.socket(zmq.REP)
# socket.bind("tcp://*:5555")

width  = cap.get(3)   # float `width`
height = cap.get(4)
SCREEN_SIZE = (int(width), int(height))
fourcc = cv2.VideoWriter_fourcc(*"XVID")
Screen_out = cv2.VideoWriter(r"DataStorage\screen_output.avi", fourcc, 20.0, (SCREEN_SIZE))

Px_values = []
Py_values = []
Pz_values = []

update_nbr = 0

#This is for number of frames before next update which will increase lag in video
Frame_Update_Value = 8
pre_camera_value = []

FinalDictionaryGroup = {}
ground_z_value = 0
ground_z_values = {}
ground_id = 1
ground_ids = [5,6,7,8]
groundMarker_count = 0
ground_flag = 0



while True:
    ret, frame = cap.read()
    #frame = cv2.rotate(frame, cv2.ROTATE_180)
    #frame = cv2.flip(frame, 0)
    #frame = cv2.flip(frame, -1)
    #frame = cv2.transpose(frame)

    # write_frame(frame,Screen_out)

    # operations on the frame
    gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)

    # set dictionary size depending on the aruco marker selected
    aruco_dict = aruco.Dictionary_get(aruco.DICT_6X6_250)

    # detector parameters can be set here (List of detection parameters[3])
    parameters = aruco.DetectorParameters_create()
    parameters.adaptiveThreshConstant = 10

    # lists of ids and the corners belonging to each id
    corners, ids, rejectedImgPoints = aruco.detectMarkers(gray, aruco_dict, parameters=parameters)


    print(f"IDs: {ids}")
    # print(f"Marker corners: {corners}")
    # font for displaying text (below)
    font = cv2.FONT_HERSHEY_SIMPLEX

    # for corner in corners:
    #     x_center = (corners[0][0][0][0]+ corners[0][0][1][0]+ corners[0][0][2][0]+ corners[0][0][3][0])/4
    #     y_center = (corners[0][0][0][1]+ corners[0][0][1][1]+ corners[0][0][2][1]+ corners[0][0][3][1])/4

    tvec = [1, 0 , 0]

    # check if the ids list is not empty
    # if no check is added the code will crash
    pixel_cm_ratio = None
    if np.all(ids != None):
        # estimate pose of each marker and return the values/Users/liuting/Documents/02 Projects/STEM+C/Diagrams
        # rvet and tvec-different from camera coefficients
        aruco_perimeter = cv2.arcLength(corners[0], True)
        pixel_cm_ratio = aruco_perimeter / 20    
        rvec, tvec ,_ = aruco.estimatePoseSingleMarkers(corners, 0.05, mtx, dist)
        # print(f"tvec: {tvec}")
        (rvec-tvec).any() # get rid of that nasty numpy value array error
        aruco.drawDetectedMarkers(frame, corners)
        #aruco.drawAxis(frame, mtx, dist, rvec, tvec, 0.5)
    
    #construct the empty 4 markers' list
    for i_ground in ground_ids:
        ground_z_values[i_ground] = []

    if np.all(ids != None):
        data = {}
        datetime_object = datetime.now()
        timestamp = datetime.timestamp(datetime_object)
        
        for i in range(len(ids)):
            object_height = 0
            id_value = ids[i].tolist()[0]
            # tvec[id_value][0] = x_centerPixel
            # tvec[id_value][1] = y_centerPixel
            tmp_P = tvec[i].tolist()[0]
            tmp_R = rvec[i].tolist()[0]
            
            print(id_value)
            print(tmp_P)

            tmp_P[0] = get_scale(tmp_P[0],-1.5,1.5,-80,80)
            tmp_P[1] = get_scale(tmp_P[1],-1,1,-50,50)
            tmp_P[2] = get_scale(tmp_P[2],0,1,0,30)

            r_mat, _ = cv2.Rodrigues(rvec[i])
            r_euler = R.from_matrix(r_mat).as_euler('zyx', degrees=True)

            if id_value not in FinalDictionaryGroup and id_value not in ground_ids:
                 FinalDictionaryGroup[id_value] = []
        
            # uses 1 marker to check the ground plane
            # if (id_value == ground_id and ground_flag == 0):
            #     ground_z_value = tmp_P[2]
            #     object_height = tmp_P[2]-ground_z_value
            #     ground_flag = 1

            # FinalDictionaryGroup[id_value].append([tmp_P[0], tmp_P[2]-object_height, tmp_P[1], r_euler[1], r_euler[0], 0])  
            
            # construct the list of 4 ground markers' z values
            if (id_value in ground_ids and groundMarker_count != 4):
                    ground_z_values[id_value].append(tmp_P[2])
                    groundMarker_count += 1
                    #print(f"One ground marker z: {tmp_P[2]}")

            #only get the height (for each id) once
            if (groundMarker_count == 4 and ground_flag == 0):
                ground_z_value = np.mean(list(ground_z_values.values()))
                print(f"Mean Ground Z Value: {ground_z_value}")
                object_height = tmp_P[2]-ground_z_value
                ground_flag = 1
            
            #set the z value for each id based on it's height (avoid ground_ids, otherwise FinalDictionaryGroup won't append and get new values for ground_ids)
            #if (ground_flag == 1):
            if id_value not in ground_ids:
                #FinalDictionaryGroup[id_value].append([tmp_P[0], tmp_P[2]-object_height, tmp_P[1], r_euler[1], r_euler[0], 0])
                FinalDictionaryGroup[id_value].append([tmp_P[0], tmp_P[2], tmp_P[1], r_euler[1], r_euler[0], 0])    
        

    else:
        badddd = 'bad'

    update_nbr += 1
    if update_nbr == Frame_Update_Value:
        update_nbr = 0
        key_groups = list(FinalDictionaryGroup.keys())
        #print(f"key_groups: {key_groups}")
        for i in key_groups:
            #if i not in ground_ids:
                tmp_array_value = FinalDictionaryGroup[i]
                #print(f"FinalDictionaryGroup: {tmp_array_value}")
                tmp_array_value = np.asarray(tmp_array_value)
                tmp_array_value = np.transpose(tmp_array_value)
                #tmp_array_value = np.mean(tmp_array_value, axis=1,dtype=np.int32)
                tmp_array_value = np.mean(tmp_array_value, axis=1)
                tmp_array_value = tmp_array_value.tolist()
                FinalDictionaryGroup[i] = tmp_array_value

        data = json.dumps(FinalDictionaryGroup)
        id_keys = list(FinalDictionaryGroup.keys())
        string_timestap = int(time()*1000)
        for x in id_keys:
            #if x not in ground_ids:
                tmp_values = FinalDictionaryGroup[x]
                write_array = [string_timestap, x, 
                                tmp_values[0],tmp_values[1],tmp_values[2],
                                tmp_values[3],tmp_values[4],tmp_values[5]]
                write_array = np.array(write_array)
                df = pd.DataFrame(write_array.reshape(-1, len(write_array)))
                df.to_csv(write_csv_location,mode='a',index=False,header=False) 
        socket.send_string(data)
        FinalDictionaryGroup = {}

    # key = cv2.waitKey(3) & 0xFF
    # #print(key)
    # if key == ord('q'):  # Quit
    #     print("quit")
    #     sys.exit()
    #     #cap.release()
    #     #cv2.destroyAllWindows()
    
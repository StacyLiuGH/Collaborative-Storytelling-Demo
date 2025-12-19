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
from collections import defaultdict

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

object_height = defaultdict(list)

class Aruco_Res():
    mtx = np.empty([3,3])
    dist = np.empty([5,1])

    # epoch表示为探测成功的历元，fail表示为探测失败的历元
    epoch = 0
    fail = 0
    markerSize = 6
    totalMarkers = 250
    markerlength = 0.083
    groundMarker_count = 0
    ground_flag = 0

    detect_or_not = 0

    covariance_x = 0.5
    covariance_z = 0.5

    # video stream
    cap = cv2.VideoCapture(1)

    if not cap. isOpened():
        raise IOError("Cannot open webcam")

    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1920)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 1080)

    # time 为从视频中获取的时间戳, 单位为秒
    # dtime 为高斯马尔可夫过程的相关时间，默认为1/60（相邻帧之间的时间）
    time = 0
    dtime = 1 / 60

    ids = []
    pre_ids = []
    # transform_translation
    stat_transform_translation_x = defaultdict(list)
    stat_transform_translation_y = defaultdict(list)
    stat_transform_translation_z = defaultdict(list)

    # transform_rotation: quanternion
    stat_transform_rotation_x = defaultdict(list)
    stat_transform_rotation_y = defaultdict(list)
    stat_transform_rotation_z = defaultdict(list)
    stat_transform_rotation_w = defaultdict(list)

    # prediction - transform_translation
    transform_translation_x = defaultdict(list)
    transform_translation_y = defaultdict(list)
    transform_translation_z = defaultdict(list)

    # prediction - transform_rotation
    transform_rotation_x = defaultdict(list)
    transform_rotation_y = defaultdict(list)
    transform_rotation_z = defaultdict(list)
    transform_rotation_w = defaultdict(list)

    # transform_translation_dif: first derivative of transform_translation
    stat_transform_translation_x_dif = defaultdict(list)
    stat_transform_translation_y_dif = defaultdict(list)
    stat_transform_translation_z_dif = defaultdict(list)

    # transform_rotation_dif: first derivative of transform_rotation
    stat_transform_rotation_x_dif = defaultdict(list)
    stat_transform_rotation_y_dif = defaultdict(list)
    stat_transform_rotation_z_dif = defaultdict(list)
    stat_transform_rotation_w_dif = defaultdict(list)

    # Initialization: 状态量和观测值的初始化
    # xt是待估状态 (14*1)
    # zt是观测值 (7*1)
    # omegat 表示 xt 的方差 (14*1)
    # vt 表示 zt 的方差 (7*1)
    H = np.empty([7, 14], dtype=float)
    A = np.empty([14, 14], dtype=float)
    #xt = {0, np.empty([14, 1], dtype=float)}
    xt = {}  #initialization needed
    #xt = defaultdict(lambda: np.ndarray(0))
    Pt = np.eye(14, dtype=float)
    #zt = np.empty([7, 1], dtype=float)
    zt = {}
    omegat = covariance_x * np.eye(14, dtype=float)
    vt = covariance_z * np.eye(7, dtype=float)
    #x_pre = np.empty([14, 1], dtype=float)
    x_pre = {}
    P_pre = np.eye(14, dtype=float)


    def aruco_tracking(self):
        #### camera calibration
        if(self.epoch == 0):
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

            ## create charuco board
            aruco_dict = aruco.Dictionary_get(aruco.DICT_6X6_250)
            board = aruco.CharucoBoard_create(7, 5, 1, .8, aruco_dict)

            # iterating through all calibration images
            images = glob.glob('calib_images/charuco/*.jpg')                                           

            ### regular 9*6 chessboard calibration
            # for fname in images:
            #     img = cv2.imread(fname)
    
            #     # print(fname)
            #     gray = cv2.cvtColor(img,cv2.COLOR_RGB2GRAY)
            #     # find the chess board (calibration pattern) corners
            #     ret, corners = cv2.findChessboardCorners(gray, (9,6), None)
    
            #     # if calibration pattern is found, add object points,
            #     # image points (after refining them)
            #     if ret == True:
            #         objp = objp.reshape(-1,1,3)
            #         # Refine the corners of the detected corners
            #         corners2 = cv2.cornerSubPix(gray,corners,(11,11),(-1,-1),criteria)
            #         imgpoints.append(corners2)
            #         objpoints.append(objp[0:corners2.shape[0]])

            #         # Draw and display the corners
            #         img = cv2.drawChessboardCorners(img, (9,6), corners2,ret)

            # ret, self.mtx, self.dist, rvecs, tvecs = cv2.calibrateCamera(objpoints, imgpoints, gray.shape[::-1],None,None)

            ## read_charuco_chessboards
            print("POSE ESTIMATION STARTS:")
            allCorners = []
            allIds = []
            decimator = 0
            # SUB PIXEL CORNER DETECTION CRITERION
            criteria = (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 100, 0.00001)

            for im in images:
                print("=> Processing image {0}".format(im))
                frame = cv2.imread(im)
                gray = cv2.cvtColor(frame, cv2.COLOR_BGR2GRAY)
                corners, ids, rejectedImgPoints = cv2.aruco.detectMarkers(gray, aruco_dict)
        
                if len(corners)>0:
                    # SUB PIXEL DETECTION
                    for corner in corners:
                        cv2.cornerSubPix(gray, corner, 
                                        winSize = (3,3), 
                                        zeroZone = (-1,-1), 
                                        criteria = criteria)
                    res2 = cv2.aruco.interpolateCornersCharuco(corners,ids,gray,board)        
                    if res2[1] is not None and res2[2] is not None and len(res2[1])>3 and decimator%1==0:
                        allCorners.append(res2[1])
                        allIds.append(res2[2])              
        
                decimator+=1   

            imsize = gray.shape

            ## Calibrates the camera using the dected corners.
            print("CAMERA CALIBRATION")
    
            cameraMatrixInit = np.array([[ 1000.,    0., imsize[0]/2.],
                                        [    0., 1000., imsize[1]/2.],
                                        [    0.,    0.,           1.]])

            distCoeffsInit = np.zeros((5,1))
            flags = (cv2.CALIB_USE_INTRINSIC_GUESS + cv2.CALIB_RATIONAL_MODEL + cv2.CALIB_FIX_ASPECT_RATIO) 
            #flags = (cv2.CALIB_RATIONAL_MODEL) 
            (ret, self.mtx, self.dist, 
            rvecs, tvecs,
            stdDeviationsIntrinsics, stdDeviationsExtrinsics, 
            perViewErrors) = cv2.aruco.calibrateCameraCharucoExtended(
                            charucoCorners=allCorners,
                            charucoIds=allIds,
                            board=board,
                            imageSize=imsize,
                            cameraMatrix=cameraMatrixInit,
                            distCoeffs=distCoeffsInit,
                            flags=flags,
                            criteria=(cv2.TERM_CRITERIA_EPS & cv2.TERM_CRITERIA_COUNT, 10000, 1e-9))

        #### real-time tracking
        ret, frame = self.cap.read()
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
        corners, self.ids, rejectedImgPoints = aruco.detectMarkers(gray, aruco_dict, parameters=parameters)


        print(f"IDs: {self.ids}")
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


        if np.all(self.ids != None):
            self.epoch += 1
            self.detect_or_not = 1

            # estimate pose of each marker and return the values/Users/liuting/Documents/02 Projects/STEM+C/Diagrams
            # rvet and tvec-different from camera coefficients
            aruco_perimeter = cv2.arcLength(corners[0], True)
            pixel_cm_ratio = aruco_perimeter / 20    
            rvec, tvec ,_ = aruco.estimatePoseSingleMarkers(corners, self.markerlength, self.mtx, self.dist)
            # print(f"tvec: {tvec}")
            (rvec-tvec).any() # get rid of that nasty numpy value array error
            aruco.drawDetectedMarkers(frame, corners)
            #aruco.drawAxis(frame, mtx, dist, rvec, tvec, 0.5)

            data = {}
            datetime_object = datetime.now()
            timestamp = datetime.timestamp(datetime_object)

            # dictionary initialization
            for i in range(len(self.ids)):
                id_value = self.ids[i].tolist()[0]
                self.xt[id_value] = np.empty([14, 1], dtype=float)
                self.x_pre[id_value] = np.empty([14, 1], dtype=float)
                self.zt[id_value] = np.empty([7, 1], dtype=float)
                object_height[id_value] = 0
                #print(self.xt[id_value])


            # build the translation & rotation dictionaries of detected markers
            for i in range(len(self.ids)):
                id_value = self.ids[i].tolist()[0]
                # tvec[id_value][0] = x_centerPixel
                # tvec[id_value][1] = y_centerPixel
                tmp_P = tvec[i].tolist()[0]
                tmp_R = rvec[i].tolist()[0]

                print("id_value in aruco_tracking: {}".format(id_value))

                # The pose of the marker is with respect to the camera lens frame.
                # Imagine you are looking through the camera viewfinder,
                # the camera lens frame's:
                # x-axis points to the right
                # y-axis points straight down towards your toes
                # z-axis points straight ahead away from your eye, out of the camera

                # Store the translation (i.e. position) information
                self.transform_translation_x[id_value] = tvec[i][0][0]
                self.transform_translation_y[id_value] = tvec[i][0][1]
                self.transform_translation_z[id_value] = tvec[i][0][2]

                # Store the rotation information
                r_mat, _ = cv2.Rodrigues(rvec[i])
                
                #rotation_matrix = np.eye(4)
                #rotation_matrix[0:3, 0:3] = cv2.Rodrigues(np.array(rvec[i][0]))[0]

                r = R.from_matrix(r_mat)
                # r = R.from_matrix(rotation_matrix[0:3, 0:3])
                # r_euler = R.from_matrix(r_mat).as_euler('zyx', degrees=True)
                # print("rotation_euler: {}".format(r_euler))
                quat = r.as_quat()

                print("rotation_quaternion: {}".format(quat))

                # Quaternion format
                self.transform_rotation_x[id_value] = quat[0]
                self.transform_rotation_y[id_value] = quat[1]
                self.transform_rotation_z[id_value] = quat[2]
                self.transform_rotation_w[id_value] = quat[3]

                #print("transform_translation_x[id_value]: {}".format(self.transform_translation_x[id_value]))
                #print(tmp_P)
      
                #construct the empty 4 markers' list
                for i_ground in ground_ids:
                    ground_z_values[i_ground] = []

                # uses 1 marker to check the ground plane
                # if (id_value == ground_id and ground_flag == 0):
                #     ground_z_value = tmp_P[2]
                #     object_height = tmp_P[2]-ground_z_value
                #     ground_flag = 1

                # FinalDictionaryGroup[id_value].append([tmp_P[0], tmp_P[2]-object_height, tmp_P[1], r_euler[1], r_euler[0], 0])  
            
                # construct the list of 4 ground markers' z values
                if (id_value in ground_ids and self.groundMarker_count != 4):
                    ground_z_values[id_value].append(self.transform_translation_z[id_value])
                    self.groundMarker_count = self.groundMarker_count + 1
                    #print(f"One ground marker z: {tmp_P[2]}")

                #only get the height (for each id) once
                if (self.groundMarker_count == 4 and self.ground_flag == 0):
                    ground_z_value = np.mean(list(ground_z_values.values()))
                    print(f"Mean Ground Z Value: {ground_z_value}")
                    object_height[id_value] = self.transform_translation_z[id_value]-ground_z_value
                    self.ground_flag = 1
            
                # #set the z value for each id based on it's height (avoid ground_ids, otherwise FinalDictionaryGroup won't append and get new values for ground_ids)
                # #if (ground_flag == 1):
                # if id_value not in ground_ids:
                #     FinalDictionaryGroup[id_value].append([tmp_P[0], tmp_P[2]-object_height, tmp_P[1], r_euler[1], r_euler[0], 0])  
        
        else:
            badddd = 'bad'

        cv2.imshow('frame',frame)
        key = cv2.waitKey(1)

        if key == 27:  # esc to quit
            print('esc break...')
            self.cap.release()
            cv2.destroyAllWindows()

        if key == ord(' '):  # save an image
            filename = str(time.time())[:10] + ".jpg"
            cv2.imwrite(filename, frame)


    def Kalman_Filter(self):
        # xˆk/k−1 = Φk/k−1xˆk−1
        # Pk/k−1 = Φk/k−1Pk−1ΦT k/k−1 + Γk−1Qk−1ΓT k−1
        # H - Measurement matrix
        H_left = np.eye(7, dtype=float)
        H_right = np.zeros([7, 7], dtype=float)
        self.H = np.hstack((H_left, H_right))

        # A - Transition matrix
        A_eye = np.eye(7, dtype=float)
        A_dtime = self.dtime * np.eye(7, dtype=float)
        A_up = np.hstack((A_eye, A_dtime))
        A_zeros = np.zeros([7, 7], dtype=float)
        A_down = np.hstack((A_zeros, A_eye))
        self.A = np.vstack((A_up, A_down))

        print("epoch: {}".format(self.epoch))

        if np.all(self.ids != None):
            # if (self.epoch != 1 and np.all(self.pre_ids == None)):
            #         self.pre_ids = self.ids
            # else: 
                for i in range(len(self.ids)):
                    #print("id numbers: {}".format(len(self.ids)))
                    id_value = self.ids[i].tolist()[0]

                    if (self.epoch == 1 or id_value not in self.pre_ids):
                        x_temp = []
                        # EPOCH 1, first predict
                        self.xt[id_value] = np.array([[self.transform_translation_x[id_value]], [self.transform_translation_y[id_value]],[self.transform_translation_z[id_value]],
                            [self.transform_rotation_x[id_value]], [self.transform_rotation_y[id_value]], [self.transform_rotation_z[id_value]],
                            [self.transform_rotation_w[id_value]], [0], [0], [0], [0], [0], [0], [0]], dtype=float)
                        self.Predict(id_value)

                        # assignment
                        self.stat_transform_translation_x[id_value] = self.x_pre[id_value][0, 0]
                        self.stat_transform_translation_y[id_value] = self.x_pre[id_value][1, 0]
                        self.stat_transform_translation_z[id_value] = self.x_pre[id_value][2, 0]
                        self.stat_transform_rotation_x[id_value] = self.x_pre[id_value][3, 0]
                        self.stat_transform_rotation_y[id_value] = self.x_pre[id_value][4, 0]
                        self.stat_transform_rotation_z[id_value] = self.x_pre[id_value][5, 0]
                        self.stat_transform_rotation_w[id_value] = self.x_pre[id_value][6, 0]
                        self.stat_transform_translation_x_dif[id_value] = self.x_pre[id_value][7, 0]
                        self.stat_transform_translation_y_dif[id_value] = self.x_pre[id_value][8, 0]
                        self.stat_transform_translation_z_dif[id_value] = self.x_pre[id_value][9, 0]
                        self.stat_transform_rotation_x_dif[id_value] = self.x_pre[id_value][10, 0]
                        self.stat_transform_rotation_y_dif[id_value] = self.x_pre[id_value][11, 0]
                        self.stat_transform_rotation_z_dif[id_value] = self.x_pre[id_value][12, 0]
                        self.stat_transform_rotation_w_dif[id_value] = self.x_pre[id_value][13, 0]
                   
                    else:
                        self.xt[id_value] = np.array([[self.stat_transform_translation_x[id_value]], [self.stat_transform_translation_y[id_value]], [self.stat_transform_translation_z[id_value]],
                                [self.stat_transform_rotation_x[id_value]], [self.stat_transform_rotation_y[id_value]], [self.stat_transform_rotation_z[id_value]],
                                [self.stat_transform_rotation_w[id_value]],  [self.stat_transform_translation_x_dif[id_value]], [self.stat_transform_translation_y_dif[id_value]],
                                [self.stat_transform_translation_z_dif[id_value]], [self.stat_transform_rotation_x_dif[id_value]], [self.stat_transform_rotation_y_dif[id_value]],
                                [self.stat_transform_rotation_z_dif[id_value]], [self.stat_transform_rotation_w_dif[id_value]]], dtype=object)

                        self.zt[id_value] = np.array([[self.transform_translation_x[id_value], self.transform_translation_y[id_value],
                                 self.transform_translation_z[id_value], self.transform_rotation_x[id_value], self.transform_rotation_y[id_value],
                                 self.transform_rotation_z[id_value], self.transform_rotation_w[id_value]]]).transpose()
                        self.Predict(id_value)
                        self.Update(id_value)

                        # save results
                        self.stat_transform_translation_x[id_value] = self.xt[id_value][0, 0]
                        self.stat_transform_translation_y[id_value] = self.xt[id_value][1, 0]
                        self.stat_transform_translation_z[id_value] = self.xt[id_value][2, 0]
                        self.stat_transform_rotation_x[id_value] = self.xt[id_value][3, 0]
                        self.stat_transform_rotation_y[id_value] = self.xt[id_value][4, 0]
                        self.stat_transform_rotation_z[id_value] = self.xt[id_value][5, 0]
                        self.stat_transform_rotation_w[id_value] = self.xt[id_value][6, 0]
                        self.stat_transform_translation_x_dif[id_value] = self.xt[id_value][7, 0]
                        self.stat_transform_translation_y_dif[id_value] = self.xt[id_value][8, 0]
                        self.stat_transform_translation_z_dif[id_value] = self.xt[id_value][9, 0]
                        self.stat_transform_rotation_x_dif[id_value] = self.xt[id_value][10, 0]
                        self.stat_transform_rotation_y_dif[id_value] = self.xt[id_value][11, 0]
                        self.stat_transform_rotation_z_dif[id_value] = self.xt[id_value][12, 0]
                        self.stat_transform_rotation_w_dif[id_value] = self.xt[id_value][13, 0]

                    if id_value not in FinalDictionaryGroup and id_value not in ground_ids:
                        FinalDictionaryGroup[id_value] = []

    def Predict(self, id):
        print("key id_value: {}".format(id))
        print("xt[id_value] shape: {}".format(self.xt[id].shape))
        print("xt[id_value]: {}".format(self.xt[id]))

        #print("A shape: {}".format(type(self.A)))
        print("A shape: {}".format(self.A.shape))

        self.x_pre[id] = np.dot(self.A, self.xt[id])
            
        self.P_pre = np.dot(self.A, np.dot(self.Pt, self.A.transpose())) + self.omegat

    def Update(self, id):
        Mat1 = np.dot(self.H, np.dot(self.P_pre, self.H.transpose())) + self.vt
        Kk = np.dot(self.P_pre, np.dot(self.H.transpose(), np.linalg.inv(Mat1)))
        self.xt[id] = self.x_pre[id] + np.dot(Kk, (self.zt[id] - np.dot(self.H, self.x_pre[id])))

        Mat2 = np.eye(14) - np.dot(Kk, self.H)
        self.Pt = np.dot(Mat2, np.dot(self.P_pre, Mat2.transpose())) \
                  + np.dot(Kk, np.dot(self.vt, Kk.transpose()))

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

context = zmq.Context()
socket = context.socket(zmq.PUB)
socket.bind("tcp://127.0.0.1:5000")


Marker = Aruco_Res()

while True:
    Marker.aruco_tracking()

    if(Marker.detect_or_not == 1):
        # if the previous frame got lost  
        if (Marker.epoch != 1 and np.all(Marker.pre_ids == None)):
                Marker.pre_ids = Marker.ids
                continue
        Marker.Kalman_Filter()
        for key in FinalDictionaryGroup:
            print("id_value: {}".format(key))

            # Map to unity scene
            pos_x = float(get_scale(Marker.stat_transform_translation_x[key],-1.5,1.5,-80,80))
            pos_y = float(get_scale(Marker.stat_transform_translation_y[key],-1,1,-50,50))
            pos_z = float(get_scale(Marker.stat_transform_translation_z[key]-object_height[key],-1.5,1.5,0,30))

            print("object_height: {}".format(object_height[key]))
            print("pos_z: {}".format(Marker.stat_transform_translation_z[key]))
        
            r_quat = [Marker.stat_transform_rotation_x[key], 
                                    Marker.stat_transform_rotation_y[key], 
                                    Marker.stat_transform_rotation_z[key],
                                    Marker.stat_transform_rotation_w[key]]

            rot = R.from_quat(r_quat)
            rot_euler = rot.as_euler('xyz', degrees=True)
            # print("roll_x: {}".format(rot_euler[0]))
            # print("pitch_y: {}".format(rot_euler[1]))
            # print("yaw_z: {}".format(rot_euler[2]))

            FinalDictionaryGroup[key] = [pos_x, pos_y, pos_z, rot_euler[0], rot_euler[1], rot_euler[2]]


    data = json.dumps(FinalDictionaryGroup)

    # write to csv
    id_keys = list(FinalDictionaryGroup.keys())
    string_timestap = int(time()*1000)
    for x in id_keys:
            tmp_values = FinalDictionaryGroup[x]
            write_array = [string_timestap, x, 
                                tmp_values[0],tmp_values[1],tmp_values[2],
                                tmp_values[3],tmp_values[4],tmp_values[5]]
            write_array = np.array(write_array)
            df = pd.DataFrame(write_array.reshape(-1, len(write_array)))
            df.to_csv(write_csv_location,mode='a',index=False,header=False) 

    socket.send_string(data)
    FinalDictionaryGroup = {}
    Marker.pre_ids = Marker.ids
   
    # update_nbr += 1
    # if update_nbr == Frame_Update_Value:
        
    #     update_nbr = 0
    #     key_groups = list(FinalDictionaryGroup.keys())
    #     #print(f"key_groups: {key_groups}")
    #     for i in key_groups:
    #         #if i not in ground_ids:
    #             tmp_array_value = FinalDictionaryGroup[i]
    #             #print(f"FinalDictionaryGroup: {tmp_array_value}")
    #             tmp_array_value = np.asarray(tmp_array_value)
    #             tmp_array_value = np.transpose(tmp_array_value)
    #             #tmp_array_value = np.mean(tmp_array_value, axis=1,dtype=np.int32)
    #             tmp_array_value = np.mean(tmp_array_value, axis=1)
    #             tmp_array_value = tmp_array_value.tolist()
    #             FinalDictionaryGroup[i] = tmp_array_value

    #     data = json.dumps(FinalDictionaryGroup)
    #     id_keys = list(FinalDictionaryGroup.keys())
    #     string_timestap = int(time()*1000)
    #     for x in id_keys:
    #         #if x not in ground_ids:
    #             tmp_values = FinalDictionaryGroup[x]
    #             write_array = [string_timestap, x, 
    #                             tmp_values[0],tmp_values[1],tmp_values[2],
    #                             tmp_values[3],tmp_values[4],tmp_values[5]]
    #             write_array = np.array(write_array)
    #             df = pd.DataFrame(write_array.reshape(-1, len(write_array)))
    #             df.to_csv(write_csv_location,mode='a',index=False,header=False) 
    #     socket.send_string(data)
    #     FinalDictionaryGroup = {}




    
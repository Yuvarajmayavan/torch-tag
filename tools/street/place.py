# Which map the tools work on: MAP=street (the first one) or MAP=harbour.   M: its shapes, N: the numbers the tools need
import os,types
MAP=os.environ.get('MAP','street'); ST=os.environ.get('ST','/tmp/hb/' if MAP=='harbour' else '/tmp/st/'); os.environ['ST']=ST
import street
import numpy as np
if MAP=='harbour': import harbour as M
else: import map as M
def library(path=None):
    if MAP=='harbour': street.library(os.environ.get('ST0','/tmp/st/')); street.library2(ST)
    else: street.library(ST)
N=types.SimpleNamespace()
if MAP=='harbour':
    A=M.AREA; N.x0,N.x1,N.z0,N.z1=A['x0'],A['x1'],A['z0'],A['z1']; N.floors=M.FLOORS; N.stairs=M.stairs(); N.high=M.high(); N.sea=M.SEA; N.top=5.0; N.spots=M.SPOTS
    N.group=lambda x,y,z:('far%d%d'%(x>0,z>0)) if x<-35.4 or x>35.4 or z<-20.5 or z>18.4 else 'near%d%d'%(min(6,int((x+35.4)/10.12)),0 if z<-15.2 else 1 if z<-5.3 else 2 if z<5.3 else 3 if z<13.05 else 4)
else:
    N.x0,N.x1,N.z0,N.z1=-25,25,-12.5,15; N.floors=[(0.,lambda X,Z:X<99,[(-23,-3),(23,-3)]),(3.5,lambda X,Z:(np.abs(X)<8.8)&(Z<-5.2),[(0,-7),(-7.8,-8),(7.8,-8)])]; N.stairs=[(s*(14.4-5.4*t),.05+3.45*t+1.6,-7.9) for s in(-1,1) for t in np.linspace(0,1,12)]; N.high=[q for x in range(-23,24,3) for q in((x,3.2,0.2),(x,5.5,.2),(x,8.5,-1.0))]; N.sea=None; N.top=4.6
    N.spots=dict(gold=(0,3.5,-7.6,0),tea0=(-.2,.14,-4.3,0),tea1=(15.6,.14,8.3,0),tea2=(-13.6,.05,-10.4,0),speed=(-9,0,0,90),school=(24.4,0,3.3,-136),foe=(22.,0,-1.5,0),lesson=(2,0,0,0),west=(-18,0,0,90),mid=(0,0,0,0),east=(18,0,0,-90))
    N.group=lambda x,y,z:('far%d%d'%(x>0,z>1)) if x<-25.4 or x>25.4 or z<-12.9 or z>15.4 else 'near%d%d'%(min(4,int((x+25.4)/10.16)),0 if z<-4.9 else 1 if z<4.9 else 2)

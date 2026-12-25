import os,sys; sys.path.insert(0,os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),'photo_skin_v4_net_small'))
import netshape; netshape.FILE='networks/shape_big.pt'; warm=netshape.warm

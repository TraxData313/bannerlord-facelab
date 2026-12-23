"""Photo skin 3 = Photo skin 2 + these. 1 switch per change; all off gives Photo skin 2 again."""
ALL=('pale','fill','eyes','shine','lids','iris','gaze','lash','whole','neck','rim','brow','ear')
#   pale  : the eyeball uses only the pale part of the game's own eye picture, no blood red corners
#   fill  : skin no photo shows takes its colour from plain skin only, never from eyebrows, eye make-up or lips
#   eyes  : around each eye the photo with that eye open paints; closed eyes only fill what the others do not show
#   shine : light reflections on nose, chin and forehead are toned down, big colour blotches on plain skin too
#   lids  : the lids always stay a little in front of the eyeball
#   iris  : a dark iris is brown, also when it mirrors blue light
#   gaze  : 3 look poses of the head (right, left, up) are no longer taken for the body sliders, so lids and eyeballs keep the fitted shape
#   lash  : hard dark bits of a photo's lash line on the upper lid go to the eye shadow colour around them
#   whole : the lips come whole from the 1 photo that shows them best with a closed mouth; the upper lip is painted from the photo, not filled in
#   neck  : the last 3 cm before the edge of the head fade into the game's own neck colours, where the body begins
#   rim   : the inner edge of the lids is dark pink like in the game's own skin, not plain skin
#   brow  : the safety margin around hair does not eat the ends of the eyebrows
#   ear   : the strip in front of the ear is plain skin too, so no ear hole of a photo is left there
ON=set(ALL)
def on(k): return k in ON

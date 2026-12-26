"""Photo skin 4 = Photo skin 3 + the switches in NEW. 1 switch per change; without NEW it gives Photo skin 3 again."""
ALL=('pale','fill','eyes','shine','lids','iris','gaze','lash','whole','neck','rim','brow','ear')
NEW=('nostril','even','seam','corner','flecks','beard','mouth','liner','rest','lashes','mouth_line')      # new in Photo skin 4; flecks, beard, mouth and liner need even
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
#   nostril: 1 dark hole per side, on the real opening; dark nostril bits of the photos beside it become skin
#   even  : 1 even skin tone across all photos; hair strands, shadows and shine of single photos are outvoted
#   flecks: crumbs of lashes around the eyes and foreign colour at the mouth corners go, only when the photos disagree
#   beard : hair around the mouth that every photo shows is a beard, not a stain: Photo skin 3 paints it, mouth included
#   mouth : how much light is taken out of the lips is measured in each photo on the skin around them, so a side-lit photo leaves no dark mouth corner
#   liner : eyeliner drawn out past the eye corner, shown by every photo, is make-up: those eyes stay as in Photo skin 3
#   rest  : the lids rest as open as in the photos, not wider (network methods only)
#   lashes: beside the bridge of the nose, a photo that is much darker than another one shows eyelashes in front of the skin (side views): the other one paints
#   mouth_line: the 3D mouth opens where the photos show the line between the lips, and the inside of the mouth stays behind shut lips, teeth included
#   corner: a lid pushed out in front of the eyeball moves as 1 soft line, not as 1 sharp peak beside the eye corner
#   seam : the mirrored copy of the other cheek takes the tone of the skin beside it, so no edge shows where it begins
ON=set(ALL+NEW)
def on(k): return k in ON

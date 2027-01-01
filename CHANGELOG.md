# Changelog

What the player notices, newest on top.

## [Unreleased]

- The download no longer gets stuck for good at "Matching the face shapes to the heads". If the graphics card gives no answer for 10 minutes, FaceLab does this step without it, and the log says where it stopped. (2027-01-01)
- People can grow old. The new button "Let this model grow old" on a model's page makes 2 older skins with wrinkles, for about 45 and 65. In a campaign, people with that face change over by themselves at 36 and 55, and the game greys their hair. It is off until you press it, takes about half a minute and 14 MB more per model, and you can undo it. (2026-12-30)
- Every model can have an age, about how old the person looks. FaceLab asks once for a new model (you can skip it), and the button Age on its page changes it. It stands beside the name in the lists, and the final appearance starts with it. (2026-12-30)
- In a campaign, people keep their own age when they get a face. Before, everybody became as old as the model, normally 30. If the model has an age, you can choose to give them that too. People who already wear a face stay as they are. (2026-12-30)

## [v0.3.2] - 2026-12-31

- The load menu shows your character with their FaceLab face. A campaign you saved before this update shows it after you save it again. (2026-12-31)

## [v0.3.1] - 2026-12-30

- New models no longer look cross-eyed: both eyes look straight ahead, and the irises no longer sit too low. Models you have already built keep their eyes until you press the new button "Straighten the eyes" on their page. It takes a few seconds, and "Old eyes back" undoes it. (2026-12-30)
- Hair and beards sit on the head: no more bald patches in short hair, and short beards no longer sink into the cheeks. The faces themselves don't change. All your finished models get it by themselves, without a new build: after the update, start the game, close it and start it again. (2026-12-29)
- 17 short beards lie closer to the skin on your models: along the jaw the gap goes from about 2.4 to 1.3 mm. The gap is in the game's own beards, everybody else keeps those. Your models keep the beard they have. (2026-12-30)
- A lord keeps the face you gave them when another mod resets their look. Before, the face was gone for good after the next save, and the lord kept the model's age. (2026-12-30)
- Many people can wear a face in 1 campaign. Before, with more than about 50 of them, the game could save the campaign but not load it again. (2026-12-30)
- After changing a finished model (lashes, eyes), 1 restart is enough, also when you just looked at the model in 3D. (2026-12-30)

## [v0.3.0] - 2026-12-28

- FaceLab can build with Intel Arc B cards too, on Windows 11. It sees by itself which card you have. Nothing changes for NVIDIA and AMD cards. Arc A cards may work, but nobody has tried one yet. Thanks to the player who tested it on an Arc B580: 97 seconds. (2026-12-28)
- When you change to a graphics card of another maker, the files for the old one no longer stay on the disk if the card check had failed, and the download bar shows the right progress. (2026-12-28)
- A photo that is turned too far to the side no longer stops the whole build with "AxisError". FaceLab skips it, builds from the other photos, and says so before and after. (2026-12-28)

## [v0.2.3] - 2026-12-28

- Realm of Thrones: finished models can be shown and customized again. That mod changes the names of all heads, and FaceLab then didn't recognise its own. An error of another mod on the face screen also no longer closes that screen when FaceLab is open from the main menu. Tested with a made-up mod that does the same, not yet with the real Realm of Thrones. (2026-12-28)
- New women get better eyelashes: they start right at the eye, also while blinking, without the bare strip of skin below them. The Cleopatra example has them too, for new players. (method v5.2) (2026-12-28)
- Women you already have can get the new lashes too: press "New lashes" on the page of the model. It takes a few seconds and 1 restart, and "Old lashes back" undoes it. (2026-12-28)

## [v0.2.2] - 2026-12-28

- FaceLab characters now have the same hairstyles, beards and markings as everybody else, also those of War Sails (3 hairstyles, 3 beards, 10 markings) and of other mods. Works for models you already have. (2026-12-28)

## [v0.2.1] - 2026-12-27

- Big mods such as Realm of Thrones can no longer remove FaceLab's heads and characters when they load after it: FaceLab now always goes last by itself, wherever it stands in the load order. (2026-12-27)

## [v0.2.0] - 2026-12-27

- FaceLab can build with AMD cards too: RX 7000 and RX 9000 on Windows 11, and maybe RX 6000. It sees by itself which card you have. Nothing changes for NVIDIA cards. Thanks to kaidome, who got it working first and tested it on an RX 9070 XT, and to Romeo0505, who tested it on an RX 9060 XT. (2026-12-26)
- With an AMD card, FaceLab tells you before the download if the folder you chose is too deep for the long file names of AMD, and offers the standard one. (2026-12-26)
- When a model can't be shown, FaceLab now always says so, tells you if moving it to the end of the load order helps, and writes the exact reason into its log. (2026-12-26)

## [v0.1.2] - 2026-12-26

- Models can now also be shown in 3D and customized when a big mod removes the characters that FaceLab brings along. If a model still can't be shown, FaceLab says so, and its log says why. (2026-12-26)

## [v0.1.1] - 2026-12-26

- Fixed a crash after the restart when another installed mod only works in campaigns ("Unable to cast BasicGameStarter to CampaignGameStarter"). FaceLab now leaves that mod out while it shows characters, and writes its name into its log. (2026-12-26)

## [v0.1.0] - 2026-12-26

- FaceLab comes with example models, with their photos and the Making of pictures, so you see how a model is made before you download anything. Delete them and they stay gone (2026-12-26)
- New button "Remove everything": deletes the downloads (about 11 GB) and the preview pictures, and asks separately about your models. (2026-12-26)
- New models open their mouth between the lips, no longer through the lower lip, and no dark slit shows when it is shut (method v5.1) (2026-12-26)
- A person in the same town or castle as you wears a new face at once when you walk there. Before, companions walked around with their old face until you left and came back (2026-12-26)
- The download is safer: when a file is gone at its maker, FaceLab gets just that file another way, from our own page or from a folder "by hand" that you fill yourself (2026-12-26)
- The network for the shape of the head comes with the mod now, so a fresh install can build models right after the download (2026-12-25)
- 1 simple screen without tabs. Small buttons open your characters folder, the downloaded models and the How it works page (2026-12-25)
- The first time, a Download button on that screen gets what method v5 needs, with a progress bar. If something is deleted later, the button comes back (2026-12-25)
- Inputs, Making of and Outputs replace the list of 8 steps. While a model is built, 1 line says what is happening, and every picture names the technique behind it (2026-12-25)
- "Try again as a new model" is gone. For another try, press New model and add the photos again (2026-12-25)
- Put a backed-up character folder back into the characters folder, and it shows up by itself, ready after 1 restart. A damaged or misplaced folder gets a plain message (2026-12-25)
- Photo warnings no longer pop up. When a photo is too dark, small, one-sided or strangely coloured, the warning is written on that photo under Inputs, before you clone, and you can always go on (2026-12-25)
- 1 method for new models: v5, the former Small network with better eyes, about 1 minute per model. Every model shows the version it was made with. Photo skin 1 to 4 and Big network are no longer offered, models made with them keep their label (2026-12-25)
- New models: both eyes look the same way. The eyelids also rest as open as in your photos, so faces no longer stare (2026-12-25)
- New models: no more dark speck beside the inner corner of the eye. It was the eyelashes of side photos, painted onto the nose (2026-12-25)
- Build many models in 1 go: press Clone on as many as you like. Every row on the left shows what is done, what is being built, or its place, like "queue 2 of 10". If 1 doesn't work, the others go on (2026-12-25)
- A finished model gets its pictures from the game by itself, as soon as you leave the mouse alone for a moment. Every Save in Customize final appearance still takes new ones (2026-12-25)
- Cloning is faster: a new model takes about half as long as before, with the same result. While FaceLab is open it gets the next build ready, so that one starts at once (2026-12-25)
- Rename a model at any time, also while it is being built. 2 models can have the same name, and characters in a campaign keep their model (2026-12-25)
- New models need 1 restart of the game again, and 1 is enough for a whole queue. Showing them at once gave everybody the same plain face shape until the next start, the models themselves were never damaged (2026-12-25)
- The model lists are bigger and show the finished head beside the photo. After the first visit to Customize final appearance it is a picture from the game, with hair (2026-12-25)
- Every model in the lists shows a small photo, the method that made it, the number of photos and the date. The first photo is shown, and under Inputs you can pick another one. It never goes into a shared file (2026-12-25)
- Share this model: puts a finished model into 1 file of about 1 MB. The photos and step pictures only go in if you tick them, without place and date (2026-12-24)
- Import a model: shows the model, how it was made and by whom, then builds it from your own game in about 2 seconds. It needs no graphics card and no downloads, only 1 restart. If you already have it, you choose: keep both, or replace yours (2026-12-24)
- Back up all: all models with their photos in 1 file. Import brings them back with their dates, and people in your campaigns keep their faces (2026-12-24)
- New models made with Photo skin 4: no more grey stripes on closed eyelids (2026-12-24)
- New models made with Photo skin 4: the forehead no longer pokes through the hair, and the eyes look straight ahead instead of a little up (2026-12-24)
- First version: a FaceLab entry in the main menu makes a character from a few photos in 2 to 5 minutes (2026-12-23)
- 3 tabs: Downloads, Photos to 3D, How it works. A line at the bottom always says what comes next (2026-12-23)
- Every build shows its 8 steps live, with pictures, explanation, technical details and seconds (2026-12-23)
- Downloads tab: paths, sizes, speed and time left, download everything, remove single parts, use another folder (2026-12-23)
- Customize final appearance: hair, beard, body, height, age, voice and face in the game's own character screen. Save keeps everything in the model (2026-12-23)
- Customize final appearance is a button on the finished model, no tab of its own any more. Closing it brings you back to that model (2026-12-23)
- The clothes button in Customize final appearance works: it switches between the outfit and simple clothes with an open neck, so you can see where the head meets the body, and its shape (2026-12-23)
- A finished model says clearly that it needs 1 restart. While another model is being built, the game can restart by itself as soon as that one is finished (2026-12-23)
- The final appearance of a ready model can be changed while another model is being built (2026-12-23)
- 1 build makes 1 model. "Try again as a new model" copies the photos, and "Save as a copy" copies a finished model (2026-12-23)
- FaceLab button on every person's encyclopedia page: give them or yourself a model, change its final appearance, and take it back at any time (2026-12-23)
- Fixed: changing the final appearance in a campaign crashed the game when the encyclopedia was opened from the clan screen or another panel (2026-12-24)
- Fixed: with Windows display scaling (125%, 150%), the game shrank into a corner of the screen when FaceLab showed its first picture (2026-12-24)
- The skin catches the light like the skin of other characters, so the edge at the neck is gone. New models get it by themselves (2026-12-24)
- Step 9 shows the finished character live in 3D, with hair and clothes: drag to turn it, roll the wheel to come closer. The pictures of the last Save are beside it (2026-12-24)
- "Final touches" is now called "Customize final appearance" (2026-12-24)
- New method "Photo skin 4", preselected: photos in different light give 1 even skin with far fewer stains and patches, cleaner nostrils, and no white notch at the eye corner. Dark beards and drawn eyeliner stay. "Photo skin 3" can still be picked, 1 click to the right (2026-12-24)
- New method "Photo skin 3": no more red eye corners, eyeballs stay behind the lids, no second ear painted on the cheek, less painted shine. The upper lashes are a little softer. "Photo skin 1" and "2" can still be picked (2026-12-24)
- New method "Photo skin 2": gentler fine shaping, so no more bumps at the ears and a smoother jaw. (2026-12-23)
- Models are listed newest first, with the date and time they were added (2026-12-23)
- The panels are pink while you work on a woman and blue while you work on a man, the bars above and below stay yellow (2026-12-23)
- The build button now says "Clone her" or "Clone him" (2026-12-23)
- New last step "In the game": each Save in Customize final appearance takes 2 pictures of the character as the game shows it, with hair and body (2026-12-23)
- Photo guide beside Add photos: which 5 to 8 real photos work, with good and bad pictures. Cleaning them with ChatGPT is an optional try at the end, with example prompts to copy. It opens by itself with your first new model (2026-12-23)
- Exiting the game asks first while a model is being built or a download is running (2026-12-23)
- "Restart the game now" goes straight back into the game, also when it was started from the launcher (2026-12-23)
- Methods can be swapped, and you can add your own (2026-12-23)
- Before a build FaceLab looks at your photos for about 10 seconds and says what may go wrong: too dark, small face, coloured light, half in shadow, no face, too few photos or no side view. You can still go on (2026-12-24)

Chapter 1: Keyboard interfacing review
0:000 secondsin my last video i built the hardware to interface a ps2 keyboard into the 6502 based computer and the program that's running right now is just
0:077 secondsprinting out the scan code of the last or the last scan code that was received from the keyboard so if i press a key like spacebar you see that we get a scan code of 41 in
0:1616 secondsdecimal and that's the scan code for the space bar if i release a key then we actually get two scan codes we get one scan code saying that the key
0:2323 secondsis being released and that's 240 and then we'll get another scan code telling us which key was released so if i release the space bar what happened was we got the 240 it
0:3232 secondsprinted that and then it printed the 41 on top of it since those scan codes come one right after the other and so that's as far as i got in the last video which you can
0:4040 secondscheck out there if you haven't already seen it but of course it's not the most interesting thing we could do with a keyboard so in this video what i want to do is write a better interrupt handler that
Chapter 2: Designing a circular buffer
0:4848 secondsactually interprets those scan codes uh and lets us print out the actual uh letters that are being typed so if we look at our program right now all we're doing when we get an interrupt
0:5757 secondsthat says a key was pressed is we're reading the scan code and putting that in this counter variable which is the thing that we're displaying to the screen i'll start by getting rid
1:041 minute, 4 secondsof all this counter stuff so we're not going to count anything and we don't really need to convert to decimal or anything in this program and replace it with basically a keyboard
1:121 minute, 12 secondsbuffer this is pretty common where you'll have a buffer where every key that's pressed gets added to the buffer and then as the software reads keys it reads them out of the
1:201 minute, 20 secondsbuffer that way if the user types a whole bunch of stuff before the software is ready to read it it can be read into that buffer and so we'll have two pointers for working with that buffer we'll have a right pointer
1:291 minute, 29 secondsand a read pointer so whenever you press a key it'll get put in the buffer at the offset specified by that right pointer and then whenever the program reads from
1:371 minute, 37 secondsthe buffer it'll read at the offset specified by the read pointer and so if those two pointers are the same then that means that we've read everything out of the buffer
1:441 minute, 44 secondsand if those two pointers are different then that means there's some keys that have been typed that are in the buffer that haven't been read yet by the software and i'm setting the location of the
1:521 minute, 52 secondskeyboard buffer in memory as zero two zero zero through zero two ff so that gives us 256 bytes in the
2:002 minuteskeyboard buffer and because the right pointer and read pointer are both eight bit values whenever either of them passes 255
2:072 minutes, 7 secondsthey'll just wrap back around to zero and as long as we assume that the user is not going to be able to type more than 256 keystrokes before the program reads from the buffer
2:162 minutes, 16 secondswe're never going to fill this up so the circular buffer ought to just work indefinitely i'll get rid of all this stuff that we're using for converting the counter
Chapter 3: Implementing the main loop
2:232 minutes, 23 secondsto decimal and printing it out on the screen and all that stuff get rid of all that and the program is going to be pretty simple we're basically just going to sit in a loop and
2:302 minutes, 30 secondsload the value of the read pointer which is just how far we've read into the keyboard buffer and then compare that to the right pointer which is how much has been written into the keyboard buffer by
2:392 minutes, 39 secondssomeone typing keys and if those aren't equal then that means that there's some keys that have been pressed that we haven't processed yet and so we'll go
2:462 minutes, 46 secondsbranch somewhere to deal with that otherwise we'll just sit in this loop and actually because these pointers are normally being updated in an interrupt
2:542 minutes, 54 secondswe should disable interrupts just for the period of time where we're loading and comparing those so they don't get changed right in the middle of us comparing so we'll set interrupt disable and then clear interrupt disable
3:033 minutes, 3 secondsjust for that for that brief period there and then if a key is pressed
3:073 minutes, 7 seconds[Applause]
3:083 minutes, 8 secondswe'll get the value of the read pointer put that in the x register and then use that as an index into the keyboard buffer to get the next key that was that was written into the keyboard
3:173 minutes, 17 secondsbuffer that we haven't yet read and so now that we've got that key in the in the a register we can go ahead and print it to the screen and we'll just use the existing
3:243 minutes, 24 secondsprint care subroutine from previous videos and we'll increment the read pointer to indicate that we've read that character and then jump back up to the top uh
3:323 minutes, 32 secondswhere we'll wait for the next key or if or if additional keys are available already then the read pointer and right pointer still won't be equal yet and we'll just keep this process going
3:403 minutes, 40 secondsuntil we've printed all the characters that are available and then we'll just sit in a loop and so that's the that's the program that i'm going to run and it's you know essentially
3:483 minutes, 48 secondsit's assuming that there's uh keys in the keyboard buffer and it uses these pointers to tell us where we are but otherwise you know this is basically just a loop that prints whatever key is
3:563 minutes, 56 secondspressed out to the screen but of course the hard part is going to be populating that keyboard buffer based on um when we get an interrupt so let's go down here to our interrupt
Chapter 4: Updating the interrupt handler
4:034 minutes, 3 secondshandler and of course this isn't uh incrementing a counter anymore so i'll rename this to keyboard interrupt i guess
4:124 minutes, 12 secondsand we're already loading the key into the a register here from port a and so instead of storing it as the counter we'll store it at an offset
4:194 minutes, 19 secondsinto keyboard buffer and then that offset and the x register will load from the right pointer so this will put the key that was pressed into the keyboard buffer at the offset of the right
4:274 minutes, 27 secondspointer and of course once we do that we'll increment that pointer and now because we're using the x register in our interrupt handler we
4:364 minutes, 36 secondsneed to make sure we push the x register onto the stack at the beginning of the interrupt handler and pull it off at the end and we can only push pull a so we have
4:454 minutes, 45 secondsto transfer x to a and vice versa so that'll make sure the keyboard interrupt handler leaves all the registers the way it found them and we actually have some
4:524 minutes, 52 secondsinitialization to do as well if we go back up here to the top right above our our main loop we want to initialize our right pointer and read pointer both to
5:005 minuteszero so that when we start out they're both pointing to the beginning of the keyboard buffer
5:055 minutes, 5 seconds[Applause]
5:075 minutes, 7 secondsand so this should work but it does have a pretty severe limitation which is that the the key that it's that it's
Chapter 5: Scan code to ASCII mapping
5:155 minutes, 15 secondsoutputting so when it's printing this character what it's doing is it's assuming that the value that's been that's in the buffer is an ascii character right because when
5:235 minutes, 23 secondswe jump to the subroutine print care to print a character to the lcd it's expecting an ascii character but right now what we're putting in the
5:305 minutes, 30 secondskeyboard buffer is just whatever we read from port a which is going to be a scan code and as we saw in the previous video the scan
5:385 minutes, 38 secondscodes are not ascii characters so ideally what we would do here is we would do sort of a mapping between them and we we can do that we can actually just
5:465 minutes, 46 secondsset up a mapping table to map the scan code to a character that way we're dealing with ascii characters once we've read it in and put it in the buffer
5:535 minutes, 53 secondsso what i'll do is i'll just go to address fe 0 0 which is in rom and create this key map and it's just going to be a bunch of byte data
6:026 minutes, 2 secondsand so this byte data will fill up 256 bytes in rom and each byte will correspond to a scan code
6:096 minutes, 9 secondsand if that scan code corresponds to a character then i'll put that character in the appropriate position otherwise i'll just put a question mark
6:176 minutes, 17 secondsthat way if we get a scan code that we don't recognize we can just print it as a question mark otherwise it'll print as the the appropriate character
6:256 minutes, 25 seconds[Applause]
6:266 minutes, 26 secondsand so here we go we've got 256 bytes and so for example this this letter c corresponds with hex21 right
6:346 minutes, 34 secondsso this this row here is 2 0 to 2f so that this is 2 0 it doesn't have a character associated with it and then scan code 2 1
6:426 minutes, 42 secondsis the scan code for the c character or for the c key i guess so in that case we'll print a c character so that's how this mapping works and we
6:516 minutes, 51 secondscan use the mapping up here because we've read the scan code from the keyboard and that's in the a register and what we can do is we can take that
6:586 minutes, 58 secondsscan code and put it in the x register by transferring a to x and then load the a register with a value from our key map offset by x which is the scan code and
7:077 minutes, 7 secondsso that would pull a value out of the key map put it in the a register and that should be the character that's associated with the key that was pressed and then that's what we'll go ahead and
7:157 minutes, 15 secondsyou know get our right pointer and put it in a buffer in the appropriate place so if i go ahead and save this assemble it
Chapter 6: Testing the basic mapping
7:227 minutes, 22 secondsand write it to the eeprom and put the eeprom back in and reset everything now we've got a blank screen here
7:307 minutes, 30 secondsand if i press a key on the keyboard so i press the a key we get well we get an a and then we get a question mark and another a
7:387 minutes, 38 secondsand that question mark is because we get the the f0 scan code that indicates that a key is being released so really what this is saying is we pressed a and then we released
7:467 minutes, 46 secondsa and so we press a few more keys you can see we see that same pattern so e
7:547 minutes, 54 secondsrelease e a t release a release t e release e r uh and so on and i just ran off the
8:038 minutes, 3 secondsscreen there but we're getting the scan codes and we're interpreting them correctly and i guess if we really wanted to uh sort of go the extra step here we
Chapter 7: Handling key release codes
8:108 minutes, 10 secondscould modify our code to detect that release key and ignore the next character if all we care about is key presses
8:188 minutes, 18 secondsso to do that we'll need a variable that indicates whether we've received that release key scan code that we can use as some state information to tell us
8:268 minutes, 26 secondswhether we can ignore the next scan code we get so i'll just create another variable here in memory at address two called keyboard flags
8:368 minutes, 36 secondsand then i'll have a flag called release which should just be that first bit in keyboard flags and you can imagine we could use this keyboard flags to keep track of other things like whether the
8:448 minutes, 44 secondsshift key is currently pressed or the control key or whatever things like that but for now i'll just use this one flag here of whether
8:518 minutes, 51 secondswe've just received a release key scan code and here we want to do is check and see if we're getting that special key
8:598 minutes, 59 secondsrelease scan code so as soon as we load the scan code we'll compare it to 0f the key release scan code
9:099 minutes, 9 secondsand if it matches we'll jump past all this stuff where we put the key in the buffer
9:139 minutes, 13 seconds[Applause]
9:199 minutes, 19 secondsinstead what we'll do is we'll just flip the release bit in the flags that keeps track of the fact that the last scan code we got was that key release scan code
9:279 minutes, 27 secondsand then of course if we didn't get a key really scan code then we'll just fall down here and we'll you know put the put the scan code into the buffer like we normally would and then of course
9:379 minutes, 37 secondswe should skip this key release stuff and just exit the interrupt handler there so that's saying this question mark here that this is the f0
9:459 minutes, 45 secondsis this question mark it's saying when we get that flip that release bit so that we know when we get the next character in this case the second a we know basically we can just ignore it
9:539 minutes, 53 secondsbecause we you know it's just telling us we released the a but we've already sort of put the a into the keyboard buffer once so we can just ignore that second
10:0110 minutes, 1 secondone so now we just need to see if we receive another scan code right after that release scan code then we want to ignore it so for that we
10:0910 minutes, 9 secondscan just go right up to the top of our keyboard interrupt handler and basically the first thing we can do is check our flags and see if we're in
10:1710 minutes, 17 secondsthat state where we just received the release scan code and if not then we want to go ahead and read the key and put it in the buffer like normal
10:2810 minutes, 28 secondsbut if we are releasing a key then we basically don't want to do anything although we do want to reset that release flag we'll go ahead and flip the release bit and update the
10:3610 minutes, 36 secondsflags registered and then we really don't want to do anything else
10:4210 minutes, 42 seconds[Applause]
10:4410 minutes, 44 secondsalthough we should read from port a because that's what resets the interrupt so we'll get the next interrupt when we get the next key press but otherwise we don't really want to do anything we just want to ignore it so we
10:5310 minutes, 53 secondscan just exit the interrupt handler at this point
11:0011 minuteslet's save this assemble it and write it to the eeprom we'll put that back in and reset everything
Chapter 8: Detecting shift key state
11:1011 minutes, 10 secondsand that didn't do anything oh i see what i did the release scan code is f0 not 0f
11:1811 minutes, 18 secondsso let's fix that and try again
11:2111 minutes, 21 seconds[Applause]
11:2311 minutes, 23 secondslet's try this reset and that's more like it
11:3311 minutes, 33 secondsand obviously there's still some room for improvement for example shift is just going to give us a question mark whenever we print it because we're not
11:4011 minutes, 40 secondsdoing anything special to handle it but let's see what it would take to handle shift properly if we go back up to the top here this
11:4811 minutes, 48 secondskeyboard flags variable i mentioned we could use it for other flags like shift that's what i'll do i'll use another bit in this flags
11:5511 minutes, 55 secondsto indicate whether the shift key is currently being held down and then we'll track that so whenever the shift key is pressed we'll flip that shift bit on
12:0212 minutes, 2 secondsand whenever the shift key is released we'll flip that shift bit off and that way at any point in time we'll know whether shift is currently being held down
12:1012 minutes, 10 secondsso flags will start out initialized to zero which did we do that we actually didn't do that so i should have done this before is initialize the keyboard flags to zero
12:1912 minutes, 19 secondsas well that way when our program starts it doesn't think we're in the middle of releasing a key or it doesn't think the shift key is currently held down and then to handle the pressing and
Chapter 9: Implementing shift functionality
12:2712 minutes, 27 secondsreleasing of shift we'll go back down to the keyboard interrupt handler and basically when we read a key in we want to check to see if it's the shift
12:3512 minutes, 35 secondskey so just like we were checking to see if we got the scan code for releasing a key we can check to see if it's the shift key
12:4212 minutes, 42 secondsso the key that's being pressed is the left shift key then we'll branch to a another label that we'll define down here called shift down and then we'll also check to see if it
12:5112 minutes, 51 secondswas the right shift key that was being pressed because there are two shift keys on the keyboard and we you know each of them sends a different scan code so we can need to check both of those
12:5812 minutes, 58 secondsbut if either of those is pressed then we'll branch down to the shift down label and the code here is actually going to look very similar to the code for the
13:0713 minutes, 7 secondskey release because we basically just want to set a flag so we'll load the keyboard flags in this case we're going to flip the shift bit on to indicate that the shift key is
13:1613 minutes, 16 secondsdown and then store those flags again and that's really all we want to do when the shift key is pressed so at that point we can just jump down
13:2313 minutes, 23 secondsand exit the inner paneler so that handles turning the shift flag on when we press the shift key now we need to handle turning the shift
13:3113 minutes, 31 secondsflag off when we release the shift key so when we release a shift key for example if we're releasing the left shift key we're going to get f0
13:3813 minutes, 38 secondsand then we're going to get one two so we get the f0 we're going to get a keyboard interrupt with the f0 and then and we're going to handle that just like we would releasing any key we're going
13:4613 minutes, 46 secondsto compare it to f0 and we're going to branch to the key release thing where we set that release bit and then we're going to be done with that first interrupt
13:5413 minutes, 54 secondsthen the second interrupt we're going to get we're going to get a 1 2 saying that the key that's being released is the left shift so we're going to get another interrupt with that one too
14:0214 minutes, 2 secondsat this point our flags are going to say that we're currently releasing a key which means we're not going to jump down to the read key instead we're going to basically do
14:1014 minutes, 10 secondsthis block of code which right now this block of code is just saying to clear the releasing bit and then just
14:1714 minutes, 17 secondsread from the 6522 register to clear the interrupt and exit so at this point we're you know this is the point where we're reading the key that's being released
14:2614 minutes, 26 secondsbut we're just ignoring it but now what we want to do is we want to read that key and then check what it is because we actually care what that key is that we're releasing because if it happens to be one of the
14:3514 minutes, 35 secondsshift keys then we want to clear the shift flag so we'll compare that value to see if it's the left shift
14:4214 minutes, 42 secondsand if it is then we'll branch to another part of the code that we'll write for handling when the shift key is being released
14:5014 minutes, 50 secondsand now we're no longer just reading this just to clear the interrupt we're actually reading the key value that's being released and looking at it
15:0015 minutesand then we also want to check if the right shift was being released and do
15:0315 minutes, 3 secondsthe same thing
15:1315 minutes, 13 secondsso in either case when we're releasing a shift key we want to flip that shift bit back presumably back to zero to indicate
15:2015 minutes, 20 secondsthat the shift key is no longer pressed
15:2215 minutes, 22 seconds[Applause]
15:2415 minutes, 24 secondsand then once we've done that we're basically done processing that interrupt so at this point we aren't actually doing anything differently depending on
15:3115 minutes, 31 secondswhether shift is pressed or not but we are now keeping track of whether shift is pressed or not in our keyboard flags and so we have a
15:4015 minutes, 40 secondsbit now that's indicating whether shift is currently being held down and this will be kept up to date at all times so what do we do about that
15:4815 minutes, 48 secondswell if we come down here to where we're reading the key and right now what we're doing is we're reading the key into the a register and then we're using that
15:5715 minutes, 57 secondsputting that putting the a register into the x register and then using that as an index into the key map to get a particular character code what we want to do is we want to
16:0516 minutes, 5 secondsbasically do the same thing but have two different key maps and if shift is being held down then we'll use one key map and if it's not being held down then we'll use the other
16:1316 minutes, 13 secondskey map so after we've got the scan code in the x register we can check the flags to see if the shift key is being pressed we'll load the keyboard flags and it with that
16:2216 minutes, 22 secondsshift bit
16:2316 minutes, 23 seconds[Applause]
16:2416 minutes, 24 secondsand then branch not equal which means if the result of that and is not a not zero to uh the shifted key and so if the shift if the key if the shift key is
16:3216 minutes, 32 secondsnot being held down then it will just continue and do essentially what we're already doing so if shift is not being held down we'll just use the key map to map it to
16:4016 minutes, 40 secondsa character and then you know push it onto the keyboard buffer and i'll add a jump here so that we can add some other code here in between to
16:4816 minutes, 48 secondshandle the shifted case but for now this label and this jump aren't actually really doing anything because it's just jumping to the next line
16:5516 minutes, 55 secondsbut in this case where the shift is being held down we're going to jump down or we're going to branch down to the shifted key i can stick that in here
Chapter 10: Final testing and conclusion
17:0417 minutes, 4 secondsand here's where we can handle the case where shift is being held down and basically we're going to do the same thing and i can even copy and paste that line
17:1217 minutes, 12 secondshere but instead of mapping to a character code from keymap we can use keymap shifted which is just a different key
17:2017 minutes, 20 secondsmap that will handle the case where the keys are shifted and so we have one mapping that's done if shift is not being held down
17:2817 minutes, 28 secondsand then we jump down to push key here or a different map that if shift is being held down we would jump over that part and use
17:3517 minutes, 35 secondsthis other map to to map the character code based on a shifted key map so that shifted key map is just going to be a copy of this key map
17:4417 minutes, 44 secondsthat will change to handle the the shifted stuff so i'm going to make a copy of this and
17:5117 minutes, 51 secondsi need to move this back to fd00 so we've got enough room at the end of memory for both of these so we've got our key map and then we'll
17:5917 minutes, 59 secondshave a key map shifted and so i'll just go through this key map and for each of the keys i will just change it to the shifted
18:0718 minutes, 7 secondsversion which you know for letters is just going to be the capital version for numbers it'll be whatever symbol is associated with it and same with some of the other keys
18:1518 minutes, 15 secondsand so i'll just change that so that we get whichever character we you know we want to get for when we're holding down shift and we press the the relevant key
18:2218 minutes, 22 seconds[Applause]
18:2518 minutes, 25 secondsand so that's pretty much everything there so let's uh go ahead and give this a try
18:3218 minutes, 32 secondswe'll save it assemble it write it to the prom
18:4018 minutes, 40 secondsand let's give this a try reset so that's still working fine
18:5018 minutes, 50 secondsand if i hold down shift i get capital letters how about that so that looks like it's working so i
18:5818 minutes, 58 secondsthink i'll leave it there because i think this gives you a pretty good idea of what's possible and you can certainly use your imagination to add your own functionality if you want
19:0619 minutes, 6 secondslike pressing enter to get to a new line or pressing escape maybe to clear the screen
19:1419 minutes, 14 secondsbut hopefully with this video you've got the tools you need to come up with your own ideas and figure out how to implement them yourself and of course if you are interested in building your own computer
19:2219 minutes, 22 secondscheck out eater.net 6502 for more details on how to get started including kits and hopefully that 6502 kit really is
19:3019 minutes, 30 secondsjust a starting point because you can interface all sorts of things like i'm showing you here with the keyboard and you can come up with all kinds of your own designs and it's really cool to see
19:3819 minutes, 38 secondswhat people have been doing with it so check it out and of course as always i want to thank all my patrons whose continuing support helps make all these videos and
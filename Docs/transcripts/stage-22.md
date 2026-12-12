Chapter 1: Serial interface overview
0:000 secondsthis 6551 York chip provides an rs-232 serial interface to my breadboard 6502 computer and the serial interface is
0:077 secondsgoing to make it possible to load and run much more complex interactive programs on this computer in a previous video I showed you how this is all hooked up we've got these
0:1616 secondseight data lines here those blue wires hooking this chip to the data bus that's here and then we've got the chip select and register select lines hooked up to
0:2424 secondssome address lines and some decode logic which makes the four registers in this chip accessible at address is 5000
0:3131 secondsthrough 5003 and those four registers are the status register control register command register and then the data register
0:3939 secondswhich if you read from it is going to give you the receiver data register and if you write to it it's going to put data in the transmit data register to
0:4747 secondstransmit out previously to communicate the rs232 we were sending each beat individually here and then using carefully designed delay Loops down here
0:5555 secondsto wait the right amount of time in between bits so I'm going to delete all this because the uart is going to make all of this much simpler so I'm just going to get rid of everything except
1:031 minute, 3 secondsfor just the basic LCD routines so we can still use the LCD so we've got the initialization for that here and we've got some of the subroutines down there
1:121 minute, 12 secondsfor it but otherwise we'll get rid of all the serial stuff and to use the uart we're going to be using these four registers so the data
Chapter 2: Exploring UART registers
1:201 minute, 20 secondsstatus command and control at address is 500 one two and three so let's take a closer look at those registers we'll start with the status
1:281 minute, 28 secondsregister so if we read from the status register we're going to get a bunch of status bits that tell us various things and for right now what I want to do is
1:351 minute, 35 secondsget the 6551 and everything configured and working in kind of the simplest way possible so I'm not going to be using all of these features to start with for
1:431 minute, 43 secondsexample the interrupt bid I'm not going to be using interrupts but if I were then this bit would tell us whether the 6551 had triggered an interrupt or not
1:511 minute, 51 secondslikewise with bit 5 and 6 here DSR and DCd data set ready data carrier detect I'm not going to be using those those
1:581 minute, 58 secondswould typically be used if we were using those pins on the rs-232 interface we could feed those into the DCd and DSR
2:062 minutes, 6 secondspins of the 6551 and then read their status through the status register here but we're not using those either
2:132 minutes, 13 secondsbut what I am interested in is the transmit data register empty and receive data register full bits in the status register because those are meant to give
2:222 minutes, 22 secondsus important information about the status of sending and receiving data so the transmitter data register empty
2:292 minutes, 29 secondsbit what that does is it tells us whether the transmit data register here is empty or not and why would we care about that well when we're transmitting
Chapter 3: Transmitter register function
2:372 minutes, 37 secondsdata the way that works is we we write data to the data register and when we write data to the register it goes into the transmit data register here
2:452 minutes, 45 secondsand then it's going to be in that transmit data register in which case this should tell us that the transmit data register is not empty because we
2:522 minutes, 52 secondsjust put something there and it'll be there until it's able to transmit it because it's going to transmit it one bit at a time that's going to take some amount of time to do
3:013 minutes, 1 secondand then once it's done with that what it ought to do is it ought to then set this to empty and that tells us that that's now empty and that we're able to
3:093 minutes, 9 secondsput the next byte into that register so if we have a whole bunch of bytes to send we would put one byte into that register and then we'd you know read this
3:173 minutes, 17 secondsstatus register to wait until the transmit data register is empty and once it's empty then we can put the next byte in and it'll start transmitting that
3:263 minutes, 26 secondswhich case this will be not empty while it's transmitting once it's done transmitting it should set that to empty in which case we now notice that in the
3:343 minutes, 34 secondsnext byte put that in there and so on so if we have a bunch of bytes to send in a row the purpose of this transmit data
3:403 minutes, 40 secondsregister empty bit is to tell us when to send each bit each byte excuse me because we're sending one byte at a time
Chapter 4: Receiver register function
3:493 minutes, 49 secondssimilarly the receive data register full bit tells us when the external device that's connected to our serial Port has
3:573 minutes, 57 secondssent us something so if we've received something from that device it'll go into the receiver data register and the receive data register full bit gets set
4:064 minutes, 6 secondsso if we're expecting to receive data you know we need to be monitoring that receive data register full bit and whenever it's full we then need to read
4:144 minutes, 14 secondsfrom the data register to get that byte out of that register so that the next byte can be read so in our case what we're going to do is we're just going to
4:214 minutes, 21 secondsbe in a loop checking that receive data register full bit and if it's ever set then we read the data and we say oh
4:294 minutes, 29 secondswe've received a byte let's read that and as soon as we read it then this gets reset to not full until the next byte
4:364 minutes, 36 secondsgets received now if we happen to receive a byte and then not read it in time and then we receive another byte that's
4:434 minutes, 43 secondscalled an overflow in which case or an overrun in which case the overrun bit would get set so if we're not reading fast enough from the received data
4:514 minutes, 51 secondsregister and we got two bytes coming in or multiple bytes coming in there's no buffer here other than just that one byte so it's just going to overwrite
4:584 minutes, 58 secondseach one that comes in but it will keep track that it did that so we were able to detect that that error occurred in that we lost some data and it does that
5:075 minutes, 7 secondsby setting this overrun bit and there's also a couple other errors that it can occur we have a framing error where you know if we're expecting a certain number
5:145 minutes, 14 secondsof bits per byte and we we don't receive that number then it might detect that there's a framing error or if we've got parity enabled and there's a parity
5:225 minutes, 22 secondserror it can detect that as well so we're able to detect if some of these errors have occurred you know we may not be able to recover from it but at least we can detect it and so generally we're
5:305 minutes, 30 secondsjust reading from the status register but if you actually if you write to the status register that has a special meaning which is to reset the 6551 chip
Chapter 5: Initializing the UART
5:385 minutes, 38 secondsso we may want to do that at the beginning of our program here right after the LC de-initialization and so what we do is just write some
5:465 minutes, 46 secondsvalue to that status register and I'll just use 0 Because the actual value that we write is not all that important it's just anytime you write anything to the
5:545 minutes, 54 secondsstatus register that's just a special signal to the chip to to reset itself so we don't necessarily need to do this but I'm just kind of showing it to you
6:026 minutes, 2 secondsanyway next we've got the control register which selects the the baud rate and and stop bits and word length and so on and
6:106 minutes, 10 secondsso here we can set the number of stop bits that we want normally we would just want one stop bit so that's probably what I'm going to do is set that bit to
6:176 minutes, 17 secondszero then we've got our word length which is you know how many bits per word we're just going to be using eight bits that's pretty common so set bit six and
6:266 minutes, 26 secondsfive to zeros and then we've got our baud rate and so there's various different baud rates that are supported without you know
6:346 minutes, 34 secondshaving to do anything too complicated we can just set this to whatever baud rate we want and then we tell it that the receiver clock source is going to be
6:426 minutes, 42 secondsthat that baud rate so if I want to use the fastest pod rate 19 200 bits per second then I get to set all of these to ones and then of course we want our
6:506 minutes, 50 secondsreceiver clock to also be set to use that same baud rate so we'll set that to ones so these are all ones so if we convert that to hex we end up with one F
6:586 minutes, 58 secondsand that's going to signify that we want eight bits per word we're not going to use any parity and one stop bit and our baud rates 19 2.
7:087 minutes, 8 secondsand so then we'll store that in the control register and it's as simple as that to configure the baud rate and everything the way we want
Chapter 6: Command register configuration
7:187 minutes, 18 secondsthen we've got the command register and here is where we're setting our parity mode so if we don't want to use parity doesn't really matter what we set the parity mode to we just set parity mode
7:267 minutes, 26 secondsenabled to zero to disable parity so if we want no parity we can just set all that to zero this also has this Echo mode which is
7:347 minutes, 34 secondsanytime you receive a a byte you can automatically Echo that back I'm not going to use that so we'll just set that
7:417 minutes, 41 secondsto zero as well and then as I mentioned before we're not going to be doing anything with interrupts so I basically want to disable interrupts so a couple of these
7:507 minutes, 50 secondsoptions have interrupts disabled this option here one zero I think is what I want to use so ready to send will be
7:587 minutes, 58 secondsactive low not that we're using that pin but that's what it would be if we were in fact ready to send and then we'll disable transmit interrupts and then
8:058 minutes, 5 secondsreceiver interrupt request we want that disabled as well so we'll set that to one and then data terminal ready again we're
8:128 minutes, 12 secondsalso we haven't hooked that up either so that's this data terminal ready that's not hooked to anything ready to send not hooked anything so it
8:208 minutes, 20 secondsreally doesn't matter too much how we set these but I'm going to set that to ready because why not and it's all of that means that in HEX the command
8:288 minutes, 28 secondsregister is going to be 0b and that pretty much has the effect of you know saying that we don't want to use parity we don't want Echo and we're
8:368 minutes, 36 secondsnot going to be using interrupts and so I can go ahead and write that to the command register and so that's everything you need to do
8:448 minutes, 44 secondsin order to initialize this and of course you know if you want to use different options different baud rate whatever you can use different values here but you know the simplest configuration
8:528 minutes, 52 secondsthat's that's enough that's that'll that'll work so now if we just want to start receiving data we can basically just wait until the receive data register
Chapter 7: Receiving and displaying data
9:019 minutes, 1 secondfull bit gets set and so to do that we just want to read the status register and check to see if that bit is set and
9:089 minutes, 8 secondswait until it is so let's do that we can load the status register into the a register and then to check if we've
9:159 minutes, 15 secondsreceived any data we can and it with 0 8 hex and what that's going to do is it's going to check to see if the receive
9:229 minutes, 22 secondsdata register full bit is set that's bit three here which is the one two four eights place right so 0 8 is going to be
9:309 minutes, 30 secondsyou know just that bit so if we end it with that and that bid is set then we're going to get 0 8. if we end it with that bit and that
9:399 minutes, 39 secondsbit is not set so it's not full then we're going to get 0 because it won't matter what these other bits are so if we end it with the you know zero eight to check the receive data register full
9:489 minutes, 48 secondsand we get a zero then we know that we haven't received anything yet and we just want to stay in a loop so we're ending it to check if
9:559 minutes, 55 secondsthe receive buffer status flag is is telling us that the buffer is full and if it's not if we haven't received anything then the result of that and is
10:0310 minutes, 3 secondsgoing to be zero and we can use a branch equal which is going to Branch if it's zero back up and check the status flag again
10:1110 minutes, 11 secondsso this will just sit in this loop as long as the receive buffer is empty in other words as long as we haven't received anything we'll just keep sitting in this Loop which means that as
10:1910 minutes, 19 secondssoon as we drop out of this Loop we will have received a character from the serial interface so in that case we'll have a byte in this receive data
10:2710 minutes, 27 secondsregister and we want to read it so we can just read from the data register and put it into the a register so if we load a from the data register
10:3510 minutes, 35 secondsthat'll get that byte that we just received and then if we want we can print that to the LCD and I've already got a subroutine to do that which is
10:4210 minutes, 42 secondsjust the print care subroutine and then once we print the character to the LCD we can just jump right back up to receive wait and wait for the next
10:4910 minutes, 49 secondscharacter and it's really as simple as that to receive data so let's give this a try I'll save it
10:5610 minutes, 56 secondsassemble it and write it to the eprom now if we stick this eprom back in
11:0311 minutes, 3 secondsand reset we could pull up our terminal and give it a try of course we need to change our baud rate right which we selected 19 2 is how
11:1211 minutes, 12 secondswe configured it eight data bits no parity One Stop bit so that all looks right and so here's our terminal and if I try
11:2011 minutes, 20 secondstyping something it should show up on the LCD and look at that seems to work of course we're not receiving anything on the terminal here and it's not echoing
11:2811 minutes, 28 secondsanything because you know a we didn't turn on echoing and B we haven't written any code to send anything here so let's give that a try
Chapter 8: Transmitting data via serial
11:3611 minutes, 36 secondsnow sending a character is very similar to receiving a character so I'll just write a little subroutine here for setting a character and if we call this subroutine with the character we want to
11:4411 minutes, 44 secondssend in the a register it's really as simple as writing that character to the data register and at this point we could just return from the subroutine but remember when we write a character to
11:5311 minutes, 53 secondsthe transmit data register we are supposed to have to wait until the transmit data register empty indicates that it's empty otherwise if we just
12:0212 minutes, 2 secondscall that subroutine again to write another character to the transmit data register it's going to overwrite the character that we're trying to transmit and uh you know it's not going to
12:1012 minutes, 10 secondstransmit properly so to make this subroutine so that we can call it multiple times in a row to send multiple characters we should have the subroutine wait until it's actually done
12:1812 minutes, 18 secondstransmitting before it returns and to do that we'll just check the status register and just like when we were checking the receipt buffer status flag we can check
12:2612 minutes, 26 secondsthe transmit uh buffer status Flag by ending it with in this case 1 0 hex to check that bit
12:3512 minutes, 35 secondsand so this bit should be zero if the transmit buffer is still full and so in that case we want to just like keep looping until it's not full anymore
12:4712 minutes, 47 secondsand so what this will do is after we send the data we're going to sit in this Loop here waiting until the uart tells us that it's done transmitting and because we're
12:5612 minutes, 56 secondsloading something into the a register the polite thing to do here is to push the a register onto the stack and then when we're done mucking around with the
13:0313 minutes, 3 secondsa register pull it back off the stack before returning from the subroutine so this subroutine here should send a character and there's a couple ways we
13:1113 minutes, 11 secondscan use it one is is just to Echo what is being sent so if we go up here to where we're receiving data currently what we do is when we receive data we
13:1813 minutes, 18 secondsprint it to the LCD but we could also send it back out the rs-232 to Echo it so that way when we're typing in our
13:2713 minutes, 27 secondsterminal program instead of not seeing anything like we're currently doing we'll actually see what we're typing in the terminal program so that'll be nice the other way we can use the send
Chapter 9: Testing message transmission
13:3513 minutes, 35 secondscharacter subroutine is just to send other messages over the serial interface so if we just have a null terminated
13:4213 minutes, 42 secondsstring that we want to send it should now be pretty straightforward to do that so to send the message I'll set the x register to zero and use that to count
13:5013 minutes, 50 secondswhich character we're on then load that character from the message you know indexed by X whatever that happens to be if we load a zero which means we've
13:5913 minutes, 59 secondsgotten to the end of our string because this is a null terminated string then we jump down to uh you know where we're done
14:0614 minutes, 6 secondsso maybe that's going to be down here otherwise we send the character we just read increment X
14:1414 minutes, 14 secondsand then jump up to send the next character in the message and so that's a pretty straightforward
14:2114 minutes, 21 secondsLoop that should send our message so let's give this a try save Assemble right to the eprom
14:3014 minutes, 30 secondsget the eprom back in reset and now if I try typing something you see it's echoing in the serial terminal
14:3814 minutes, 38 secondsas well as displaying on the LCD but wait a minute you know there's something that's not working here so when we receive data here we're printing
14:4614 minutes, 46 secondsit to the LCD as well as sending it back on the serial console and sure enough we see what we type this is what I typed I typed testing and so we see that on the
14:5514 minutes, 55 secondsLCD we saw that echoing back here so it's it's doing both of those things the print care and the send care but before it did any of this it should
15:0415 minutes, 4 secondshave printed our message and it never did that so what the heck's going on there you can look through this code here so we're
15:1115 minutes, 11 secondsloading x with zero so we're going to start with message indexed you know zero so that's going to get the H so we're going to load an H into the a register
15:1915 minutes, 19 secondsand then we have a branch equal which is going to say if that's a zero then we go to done but you know H is not a zero so we're going to fall through and do a
15:2715 minutes, 27 secondssend character so it should print an H that should be the first thing it does but we don't see that we just see it do
15:3415 minutes, 34 secondsnothing until I start typing so it's like this code didn't even run so it seems like something's not working right here
Chapter 10: Identifying the hardware bug
15:4315 minutes, 43 secondswell if you didn't know better you could spend a lot of time beating your head against the wall trying to figure out what's wrong with this and that's because it turns out there's
15:5115 minutes, 51 secondsactually a hardware bug with this chip the 65 51 chip from Western Design Center specifically
15:5915 minutes, 59 secondsuh has a bug where bit four here this transmitter data register empty bit in the status register always says that
16:0716 minutes, 7 secondsit's empty and so that means when we transmit something we put it in this transmit data register you know it's going to take some time to
16:1516 minutes, 15 secondstransmit well as soon as we put that data there and we read the status register the status reader says it's empty even
16:2216 minutes, 22 secondsthough it's not and that's a bug it just always says it's empty and so if we look at our code here we go down to where we're sending a character
16:3116 minutes, 31 secondsthis whole process here where we're reading the status byte and checking the transmit buffer status flag in that byte
16:3916 minutes, 39 secondsand sitting in this Loop it doesn't do anything the first time we as soon as we send the data and we read
16:4716 minutes, 47 secondsthat status flag it immediately says it's empty and so we fall through this Branch equal and we return from the subroutine and so if we're sending this
16:5516 minutes, 55 secondsmessage where we're sending you know one character after another without waiting as soon as we send the H or I should say as soon as we put the H into the data
17:0317 minutes, 3 secondsregister it immediately says it's ready for the E and so our program is going to come right back around here and put the e in there before it's actually done
17:1117 minutes, 11 secondssending the H and so it ends up corrupting that send and ultimately it doesn't send a valid character and so nothing shows up in our terminal here
17:2017 minutes, 20 secondsnow this works for when we're echoing because we're printing one character at a time so as I'm typing here after each character I type I'm waiting
17:2917 minutes, 29 secondslong enough for it to be sent but when we send this message it's not waiting long enough because this status register is reporting the wrong data and that's
17:3717 minutes, 37 secondsjust a hardware bug when I think it's great the Western Design Center is still producing these chips at all you know in some sense This is 40 year old technology or more but
Chapter 11: Testing with vintage hardware
17:4517 minutes, 45 secondsthey're exceptionally educational and so I'm glad that they're still being produced at all but nevertheless this chip does unfortunately have a bug and I
17:5317 minutes, 53 secondscan demonstrate that by using one of the old original chips so this is an Ami chip 6551 the same sort of Chip and the
18:0118 minutes, 1 seconddate code on here says 8134 which suggests that this was manufactured the 34th week of 1981. so I pull out the
18:0918 minutes, 9 secondsWestern Design Center one that has the hardware bug and put in this Ami one I can demonstrate that there's actually nothing wrong with our code that it
18:1718 minutes, 17 secondstruly is just a hardware bug and there are a couple other subtle Hardware differences with the the new chip for example this old one I had to ground the
18:2518 minutes, 25 secondsDCd pin to get this to work let's pull up the serial terminal again and I'll clear the screen on that and then reset the computer here and you see it printed hello world right
18:3418 minutes, 34 secondsaway so this is obviously working quite a lot better and then if I type into the serial terminal you see that's working uh just the same as it was before you know both
18:4218 minutes, 42 secondsprinting on the LCD and echoing back to the serial terminal so you can see that a 6551 without a hardware bug works just fine but unfortunately you know these
18:5118 minutes, 51 secondsare getting harder and harder to find since they you know the only ones they make anymore are the Western Design Center ones and again I'm glad they make these but yeah unfortunately they do
19:0019 minuteshave the bug so how can we work around that so how are you supposed to figure out that there's actually a bug with the hardware um you know because you can really beat
Chapter 12: Implementing the workaround
19:0819 minutes, 8 secondsyour head against the wall for quite a while trying to try to get this to work well there's nothing in the data sheet that says that you know even if you go to the back there's a section here on
19:1619 minutes, 16 secondsErrata that says you know there are some known issues with this but you know if you read through this it's not the issue that we're encountering here this is
19:2319 minutes, 23 secondstalking about something different however if you look at this data sheet this is from 2007 turns out there's a newer version of this data sheet from
19:3219 minutes, 32 seconds2021 and if we go look at the section here on the status register in the latest version of the datasheet you can see they've actually changed
19:4019 minutes, 40 secondsthis so it says for a transmitter data register empty you can see a one indicates that it's empty and a zero uh well it's never zero is what it says so
19:5019 minutes, 50 secondsit actually kind of you know documents the bug uh so maybe it's not technically a bug um it is documented and there's an asterisk there that says you know uh
19:5919 minutes, 59 secondsthat the transmit data register and transmit shift register uh are loaded at the same time and so a delay should be used to ensure that the shift register
20:0720 minutes, 7 secondsis empty before the transmit data register is reloaded so they're telling you to use a delay uh before reloading the transmit data register rather than
20:1520 minutes, 15 secondstrying to read this bit 4 because as the data sheet now says bit4 is never zero during transmission well the problem is that after we send a
20:2420 minutes, 24 secondscharacter we check the status register and it immediately says that the transmit buffer is empty and the problem is that it's not empty because there's some serialization delay that it takes
20:3320 minutes, 33 secondsto send each bit of that byte out and one workaround that we can use is to add a delay here that just Waits For You
20:4020 minutes, 40 secondsknow the amount of time that it takes to transmit that entire byte and basically this delay subroutine is just going to create a loop that Loops for a period of time and so I'll use the X register to
20:4920 minutes, 49 secondscount how many times through the loop and we'll initialize that as a hundred and then each time through the loop we'll just decrement X and if x has not
20:5720 minutes, 57 secondsgotten to zero yet then we'll Branch back up to the top of the loop and we need another identifier here to Branch to because we don't want to reinitialize
21:0521 minutes, 5 secondsX again we just want to decrement it and then keep looping and then once X gets to zero it'll drop out of this Loop and we can return from the subroutine but of
21:1321 minutes, 13 secondscourse we don't want to mess up the X register so we should push X onto the stack at the beginning and pull it off the stack at the end and so that'll create a delay that's long enough to
21:2221 minutes, 22 secondsempty out that transmit register but the question is how do I know that this delay is going to be long enough you know where did I come up with you know 100 times the loop how do I know that's
21:3021 minutes, 30 secondsgoing to be enough or how do I know that's not going to be too much and it's going to slow down the serial communication well it's going to be based on the baud rate so if we're
21:3621 minutes, 36 secondssending uh 19 200 bits per second then if we take one divided by 19 200 that tells us how many seconds
21:4421 minutes, 44 secondseach bit is going to take and what we want to know is how many clock Cycles in the processor it's going to take and our processor is running at one megahertz so
21:5221 minutes, 52 secondsif we multiply this by 1 million clock cycles per second that tells us that 19 200 bits per second is one bit every 52
22:0022 minutesclock Cycles you know if our clock is running at one megahertz but we don't want this delay to be one bit time we actually want it to be the entire byte
22:0822 minutes, 8 secondsand so the byte is going to be eight bits but there's also a start bit and a stop bit so really it's going to be 10 bit times so if we multiply this by 10
22:1722 minutes, 17 secondswe really need this delay to last for 520 clock cycles and it turns out that with X initialized to 100 here that's
22:2422 minutes, 24 secondsabout what it does because this decrement X takes two clock Cycles so that's going to be 200 clock Cycles there
22:3122 minutes, 31 secondsand the branch not equal if the branch is taken is going to be three clock Cycles so that's 300 there
22:4022 minutes, 40 secondsso 200 plus 300 there's 500 clock Cycles right there just in that Loop and you get another you know close to 20 if you consider that the jump to the subroutine
22:4922 minutes, 49 secondsis going to take six clock Cycles you know pushing X onto the stack is another three loading X is another two pulling X is another four clock cycles and
22:5722 minutes, 57 secondsreturning from the subroutines another six clock Cycles so we get pretty close to that uh that goal of 520 clock Cycles
Chapter 13: Final verification
23:0523 minutes, 5 secondsso by adding this delay in here let's save that and write that to our eprom and give that a try so I've reprogrammed the eprom got the eprom back there I've
23:1423 minutes, 14 secondsswapped back to the Western Design Center uh chip and reconfigured this so it's just the way it was before and so
23:2223 minutes, 22 secondsI'll bring up our terminal and clear the screen on that and then reset the computer and it looks like maybe I tapped the reset twice we've got two hello worlds that's no problem I guess I
23:3023 minutes, 30 secondscould try again just to demonstrate that it really is working so reset there we go yeah I still think I double tapped anyway when it resets
23:3823 minutes, 38 secondsit's printing hello world okay I'm going to do this right there we go so it prints hello world when it resets and then if we type something into the terminal
23:4623 minutes, 46 secondsthat works as well so it's not ideal that we've got that Hardware bug but it is something that we can fortunately work around in software and even though
23:5423 minutes, 54 secondswe're back to using a delay Loop you know which is kind of what we're trying to get away from with the with the uart it's still much simpler than having to
24:0224 minutes, 2 secondsbit bang individual bits to transmit and receive serial data but I think this really sets us up well to run some interesting interactive programs on the
24:1124 minutes, 11 secondscomputer now that we have an easy way to transmit and receive data across the serial interface like that and so that's what I'm going to do in in the next couple videos on this is uh you know get
24:2024 minutes, 20 secondssome more interesting software running on this computer but in the meantime remember if you want to build your own 6502 breadboard computer like this I sell kits for
24:2924 minutes, 29 secondseverything you see here on my website eater.net 6502 check that out for more I've got schematics everything else you might want there and as always thanks to
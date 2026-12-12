when writing software it's common to want the computer to delay for some period of time so for example this computer i built is running a simple program that just flashes an led on and
0:088 secondsoff a few times per second and the software is pretty simple it just needs to turn the led on wait a bit and then turn the led off wait a bit and repeat
0:1818 secondsand this of course is a 6502 based computer that i built i've got a whole series of videos walking through that process and how it all works that you
0:2525 secondscan check out on my channel or my website eater.net 6502 where i've got more info and where you can get kits to build your own
0:3333 secondsbut anyway i've got this led hooked up here to bit zero of port a here and that makes it really easy to turn on and off because assuming
0:4141 secondsthe led is off which we can do by writing a zero to port a we can just increment whatever value is on port a and it'll turn that one's place bit on
0:5050 secondsand then once it's on decrementing port a will turn it off if we do this in a loop then this will flash the led basically as fast as possible but of
0:5858 secondscourse it'll be too fast to see unless we put some sort of delay in here between each of these instructions and that's what this video is about how does
1:061 minute, 6 secondsa computer produce a precisely timed delay so one thing we could do is use the no op instruction which doesn't do anything
1:141 minute, 14 secondsbut it does take some time to execute problem is it doesn't take very much time so we'd need to do a lot of these
1:211 minute, 21 secondsactually quite a lot but if we did need just a really short delay this might be practical you know you figure the processor's running at one megahertz so
1:291 minute, 29 secondseach of these no ops is going to take one clock cycle which is one microsecond so if you needed you know a few microsecond pause i guess
1:371 minute, 37 secondsthat would work but for longer pause we could use just a loop with a bunch of no ops in it so for example
1:451 minute, 45 secondswhat i'll do is i'll create a subroutine called delay where we can put a delay and that way we can call it twice
1:541 minute, 54 secondsso this way uh you know we turn our led on and then we delay for some period of time then we turn the led off and then we delay for some period of time and
2:022 minutes, 2 secondsthat's our our loop and so the question is what does this delay do like i said we can have some no op instructions in here but if we want to do a whole bunch of no op instructions what we could do
2:102 minutes, 10 secondsis just have a loop we can use the x register as a counter for a loop so load the x register with ff which is as big a value as we can put in there it's an
2:182 minutes, 18 seconds8-bit register then we'll use the decrement x instruction which will decrement and then branch not equal to delay one
2:272 minutes, 27 secondsand so what that'll do is it'll you know start with x register as ff and it'll decrement it and then if it hasn't reached zero it'll jump back up
2:352 minutes, 35 secondshere to delay one where it'll decrement it again and so if we just put a no op in here then this will execute in this case 255
2:432 minutes, 43 secondsno op instructions and then once it's done with that it returns from the subroutine and that completes our delay subroutine
2:512 minutes, 51 secondsif we want to figure out how long this delay is going to be we could you know actually figure out how long each of these instructions is so no op we know is one clock cycle decrement i think is
2:592 minutes, 59 secondsalso one clock cycle the branch not equal is maybe a couple clock cycles and so we're going to execute that 255 times you could add all
3:073 minutes, 7 secondsthat up and figure that out but another approach is just run the program and see what it does and i i like that approach because it's uh it's easier
3:163 minutes, 16 secondsso if we get that program in here and reset the computer it looks like the led is just on and i suspect what's happening is it's
3:243 minutes, 24 secondsflashing but it's probably just flashing too fast so we're not delaying long enough to to notice and we could confirm that by looking
3:313 minutes, 31 secondswith the oscilloscope here if we just probe that port there here we are in the oscilloscope and we can see it it is you know sort of
3:383 minutes, 38 secondsblinking on and off if you will but the frequency is 276 hertz so it's blinking on and off 276 times per second
3:463 minutes, 46 secondsso definitely too fast to see but if we slow it down by you know let's say a factor of 255 which which we could do with maybe another loop
3:553 minutes, 55 secondsthen we might be able to see something so let's give that a try and for that we can use the y register which is conveniently enough available so we'll load that with uh
4:034 minutes, 3 secondsff and just create another loop around this loop where when we get to the end of the the
4:104 minutes, 10 secondsthe loop for x we decrement y and then branch back up to delay two
4:184 minutes, 18 secondsand so that forms an outer loop so we have an inner loop that does 255 no ops and then an outer loop that does
4:244 minutes, 24 secondsthat 255 times so that should hopefully create a long enough delay that we'll actually be able to see something
4:314 minutes, 31 seconds[Applause]
4:334 minutes, 33 secondsso let's give this a try we'll get that in there reset and sure enough our led is blinking okay so that worked but it's got a
4:414 minutes, 41 secondscouple drawbacks and you know one is that in order to know exactly what the period is or you know essentially know exactly how this still how long this
4:494 minutes, 49 secondsdelay is you know we'd have to uh you know analyze exactly how many clock cycles each of these instructions takes and and add them up and you know
4:574 minutes, 57 secondsdepending on how many times it go through the loop and that sort of thing uh and so getting a a precise delay it's certainly possible but it's you
5:045 minutes, 4 secondsknow not exactly easy and then of course if the processor were running at a different speed then that would you know change everything of course the other disadvantage of course is that
5:135 minutes, 13 secondswhile the processor is in this loop it can't do anything else and you know maybe we want to flash an led and actually do something else instead of use all of the processor just to flash
5:225 minutes, 22 secondsan led and so the solution is usually using some sort of external hardware timer and conveniently enough we already have
5:305 minutes, 30 secondsa hardware timer this 6522 versatile interface adapter chip has got two timers built into it that we can use you
5:375 minutes, 37 secondsknow so far in my videos i've mostly just been using these uh i o ports the port a and port b which let us read and write from these 16 pins here but this
5:465 minutes, 46 secondschip has got some other functions so here are all the registers of the 6522 so we've got the output and input registers b and a which we've been using
5:545 minutes, 54 secondsas well as the data direction register for b and a which let us specify which bits our inputs and which are outputs on those two ports but
6:026 minutes, 2 secondsthen we've also got you know the timer 1 counter low and high and we've got a timer 1 latch low and high as well as
6:106 minutes, 10 secondstimer 2 counter low and high so there are actually two different timers that we can control using these registers and the two timers have slightly
6:186 minutes, 18 secondsdifferent functions timer one is a bit more capable for what we're trying to do so that's what i'll be using so if we go up to the top of the code here we'll see where we've got the
6:266 minutes, 26 secondsregisters defined already and so i'll go ahead and define timer 1 counter low and timer 1 counter high and
6:346 minutes, 34 secondsthose are register numbers four and five and of course the way we've got the 6522 hooked up everything is going to show up at address six zero zero something
6:416 minutes, 41 secondswhatever register it is so that's timer one counter low and high in registers four and five and timer one actually has several different modes
6:496 minutes, 49 secondsthat it can operate in and those are set using this auxiliary control register so there's this bit six and seven here for t1 or timer one uh timer control that
6:596 minutes, 59 secondscan be put into any of these modes and this auxiliary control register is register a number b so i can define
7:067 minutes, 6 secondsthat in the code as well and so those top two bits in the auxiliary control register control what mode the timer is in and the first one
7:137 minutes, 13 secondsi'll show you is just this first mode where they're both set to zero and we know we're not doing anything with time or two or any of this other stuff so we can actually just set this whole register to zero
7:227 minutes, 22 secondsso right here in our initialization code we've already got a zero in the a register so we'll just store that to the auxiliary control register so
7:307 minutes, 30 secondsthat'll set that to zero and that puts the counter into a one-shot mode which is basically a countdown timer so that means we'll be able to load the
7:387 minutes, 38 secondstimer with some time value and have it count down and then we can figure out when the timer expires and this part of the data sheet here on page 17 describes how that works but
7:467 minutes, 46 secondsit's a little bit confusing because there's four different registers that it uses there's the timer one latch high and latch low timer one counter high and
7:547 minutes, 54 secondstimer one counter low and basically the way it works is that the low and high in each case here together make up a 16-bit counter so overall the timer can be set
8:028 minutes, 2 secondsto any value between one and six five five three five which is you know the highest number that can be represented with 16 bits and for reading these
8:108 minutes, 10 secondsregisters the the latch so high and low to get this this these 16 bits here this latch tell us what the counter was set to in
8:188 minutes, 18 secondsother words where it started and then the 16-bit counter tells us where the counter is so as it starts counting down this will start counting down so when
8:258 minutes, 25 secondsthe timer starts this latch and this counter are equal but then as soon as it starts the the counter starts counting down uh but getting it set up initially is a little bit weird
8:348 minutes, 34 secondsbut if we go through here it just sort of describes it so it says bit six and seven of the acr logic zero so we set that so that sets the mode
8:418 minutes, 41 secondsthis is the low order timer one counter or low order or timer one latch must then be loaded with the count value so we have some count value that we want to
8:488 minutes, 48 secondscount some you know period that we want to time and so we can set that either in the the latch low or the counter low
8:578 minutes, 57 secondsand it says note that a load to the low order timer 1 counter is effectively a load to the low order timer 1 latch so
9:049 minutes, 4 secondsif we load some value into this counter it's automatically going to load that same value into the latch now it says next the high order count
9:129 minutes, 12 secondsvalue must be loaded into the high order timer 1 counter at which time the value is simultaneously loaded into the high order latch
9:219 minutes, 21 secondsso same thing we can load a value into the uh high counter and then that will load it into the the latch but loading into the uh
9:309 minutes, 30 secondsthe high counter is special because that actually is what starts the clock so it says the counter will start counting down on the next phi 2 clock so the next
9:399 minutes, 39 secondsprocessor clock following the load sequence into high order t1 counter so this high order t1 counter that's kind of your your start your
9:489 minutes, 48 secondsstart button so when you load into that it starts the counting it also says during the load sequence the contents of the low order t1 latch
9:569 minutes, 56 secondsis transferred to the low order t1 counter so it actually when we load this it does a couple things so it copies what you're loading into the the high
10:0410 minutes, 4 secondsorder latch as well as copying the contents of the low order latch back down into the low order counter as well as actually
10:1210 minutes, 12 secondsstarting the counter so anyway all of that is to say that that as as kind of a shortcut you can almost just ignore this latch altogether and just think well
10:2010 minutes, 20 secondsfirst you load the low order counter with the lower eight bits of whatever value you want to count to and then you load the high order counter
10:2710 minutes, 27 secondsand as soon as you do that you've got all 16 bits loaded in there and the counter starts right away and the fact that it's copying that into this latch
10:3510 minutes, 35 secondsis kind of beside the point we don't really care in this case however there's there's another mode that we'll talk about a little bit later where where that does come into play
10:4310 minutes, 43 secondsbut anyway once it starts counting it says you know they'll start counting down and once the the t1 counter reaches a zero count uh the interrupt flag is
10:5110 minutes, 51 secondsset so once this gets to zero it'll it'll set this interrupt and the interrupt flag is talking about is this interrupt flag register here
10:5810 minutes, 58 secondswhich is uh register 0d and if we look at this in a flag register it's got a bunch of bits for different sorts of interrupts and bit 6
11:0611 minutes, 6 secondsis timer 1. so when that timer gets to 0 it'll set this bit in the interrupt flag register so that's another register we'll need to be able to look at and so
11:1411 minutes, 14 secondsthat's the interrupt flag register and it'll be address 600d now for the delay subroutine we'll go down here and basically just get rid of
11:2211 minutes, 22 secondsall this and what we're going to replace it with is initializing that timer value and then waiting for the timer to expire and the timer 16 bits so the maximum we can
11:3111 minutes, 31 secondsget is fff which is 65 535 and this is going to be clock cycles that the timer is going to run and so
11:3911 minutes, 39 secondssince we've got a one megahertz clock that means this is going to be 65 000 microseconds or 65 milliseconds and so that's the longest we can have the timer
11:4811 minutes, 48 secondsrun for if we want to do a more round number we could do say 50 milliseconds which would be that
11:5511 minutes, 55 secondsand that would be in hex bc350 so when we load our timer that low value the low uh byte would be
12:0312 minutes, 3 secondsfive zero and the high byte would be c3 so we'll load the low one first and then the high one that'll start the timer
12:1012 minutes, 10 secondsso the low byte is five zero and that goes in the timer one counter low and the high byte is c3 and that goes in
12:1712 minutes, 17 secondstimer one counter high as soon as we store that into the timer one counter high that starts the timer so now at this point we basically just
12:2512 minutes, 25 secondsneed to wait for the timer to expire so we can just sit in a loop here checking to see if the timer's expired and we're going to know the time is
12:3312 minutes, 33 secondsexpired by looking at bit 6 in the interrupt flag register this ifr and to check that bit 6 what we can use is we
12:4012 minutes, 40 secondscan use the bit instruction the bit instruction does a few things to do a bit test it ends the the the operand with whatever's in the accumulator so
12:4812 minutes, 48 secondsyou can set certain bits in the accumulator to test those bits and then it'll set the zero flag if it matches or not but it also just copies the bit 7
12:5712 minutes, 57 secondsand bit 6 into the negative flag and the overflow flag so we're interested in bit 6 and so you can see it just copies bit
13:0513 minutes, 5 secondssix right into the overflow flag so if we do a bit test of the interrupt flag register we can then do a branch if overflow clear
13:1313 minutes, 13 secondsback to delay one what that'll do is it'll say if the overflow flag is clear after doing this uh bit test on the interrupt flag register in other words
13:2013 minutes, 20 secondsif bit six is clear then just jump back up to delay and just sit in this loop and so essentially we're sitting in this loop these three
13:2713 minutes, 27 secondslines here until bit six gets flipped in the interrupt flag register and so bit six being set uh means that there's a set by timeout of
13:3613 minutes, 36 secondstimer one and then we can clear it um by reading timer one counter low so once we drop out of this loop here if
13:4313 minutes, 43 secondswe just read from timer one counter low that'll reset that that flag to sort of acknowledge that we've we've detected that the timer has expired so that's our
13:5113 minutes, 51 secondsnew delay routine so this will delay for exactly 50 milliseconds let's give it a try so install the new program here and
13:5913 minutes, 59 secondsreset and there we go it's blinking and with a 50 millisecond delay between when it turns on and off that'll be 100
14:0714 minutes, 7 secondsmilliseconds per cycle or in other words it'll flash about 10 times per second which is what it appears to be doing so that seems to work but you know it's
14:1514 minutes, 15 secondsgot some drawbacks as well at least in theory though during this loop here we could uh do stuff you know between each time we check to see if the
14:2414 minutes, 24 secondstimer's expired and it wouldn't really matter how long that stuff took if it was you know at least as long as it wasn't more than you know tens of milliseconds because the
14:3114 minutes, 31 secondstimer is running independently so so at least in theory we have the ability to to maybe do some other stuff while the timer is running although the program's not really structured all that well for
14:4014 minutes, 40 secondsit but we're also limited here because the the maximum delay we can do is is 65 000 cycles or in our case with our clock
14:4714 minutes, 47 secondsit'd be 65 microseconds you know if we wanted a longer delay we could just call the routine multiple times
14:5514 minutes, 55 secondsbut there's actually still a better way that brings me to the second mode for the timer which is free run mode which you set by setting this t1 timer control
15:0315 minutes, 3 secondsto zero one and that gives you continuous interrupts so basically if we look back at this here we've got our
15:1115 minutes, 11 secondscounter and our latches and before what would happen is we would load this counter up and it would count down and when it got to zero we would get that interrupt where we get notified
15:1915 minutes, 19 secondsin free run mode what happens is when this gets to zero we get notified but then it immediately restarts by loading whatever's in those latches and resets
15:2615 minutes, 26 secondsthe timer and starts all over again and so that's where you see the value of having a separate latch which indicates what the timer should reset to when it resets
15:3515 minutes, 35 secondsand the data sheet describes you know how how that works exactly so you know it talks about if you reset by loading the counter while it's counting it'll
15:4415 minutes, 44 secondsreset the counter right away whereas if you load the latches while it's counting then you're configuring what it should reset to once the current counter
15:5115 minutes, 51 secondsexpires so it gives you a fair amount of flexibility but i think the most useful way to use it is as an interval timer that just triggers at a predictable interval so if
15:5915 minutes, 59 secondswe look at the code what i'm going to do is instead of setting up the timer here when we want to initiate a delay i'm going to set up the timer at the
16:0716 minutes, 7 secondsvery beginning of the program so when the computer first resets i'm going to have it run an initialized timer routine and it'll actually get rid of all this
16:1516 minutes, 15 secondsdelay stuff and then the init timer routine will be where we first initialize the value that
16:2216 minutes, 22 secondswe want for our timer and then since the timer is going to be running in free run mode we'll want to set the the first two bits
16:3016 minutes, 30 secondsthis timer control of the auxiliary control register the acr we want to set that to 0 1 so that we get continuous interrupts
16:3716 minutes, 37 secondsso before we were up here initializing the acr register to to 0.
16:4316 minutes, 43 secondsinstead what i'll do is when we initialize the timer we'll set the acr to have those first two bits be 0 and that'll put the timer into free run
16:5116 minutes, 51 secondsmode that'll cause the timer to trigger uh you know continuously at whatever interval we set here and then as for that interval we want it
16:5916 minutes, 59 secondsto trigger fairly frequently so i'm going to set it to 10 milliseconds which would be 10 000 microseconds although actually
17:0717 minutes, 7 secondsyou got to pay attention to your data sheet because what you see here is is in this uh free run mode we're going to get these interrupts irqb
17:1517 minutes, 15 secondsthat's our interrupt it's going to happen every n plus 2 cycles so if we want these interrupts to come every 10 milliseconds
17:2317 minutes, 23 secondswe actually don't want 10 000 microseconds we want 9000 whoops we want 9998
17:3217 minutes, 32 secondsthat way n plus two is going to give us a period of ten thousand so we convert that to hex it's two seven
17:3917 minutes, 39 secondszero e so the counter low byte we wanna set to zero e and the counter high byte we wanna set to two seven so the counter
17:4617 minutes, 46 secondslow will be 0 e and the counter high will be 2 7. so this will cause that timer to trigger interrupts every 10 milliseconds
17:5417 minutes, 54 secondsbut then as to how we detect that interrupt there's actually sort of two ways the one we saw is this interrupt flags register we can look at that and see if that bit 6 is set and that's what
18:0318 minutes, 3 secondswe were doing before but in order to detect that we have to pull this interrupt flags register and continuously check to see if that bit's set
18:1118 minutes, 11 secondswe can also have the 6522 actually trigger and interrupt a processor interrupt by setting a bit in the interrupt enable register so there's a corresponding bit
18:2018 minutes, 20 secondsin the interrupt enable register for timer 1 that we can set and so if we set this interrupt enable register which is 0e if we set that register and we have the
18:2818 minutes, 28 secondsset bit set and the timer 1 bit set that will enable interrupts for timer 1 and we'll actually get an irq an interrupt request that will trigger when the timer
18:3718 minutes, 37 secondsexpires so the interrupt enable register is another register here and it's a register address e so 600e
18:4818 minutes, 48 secondsand so if we set the first two bits of that so the first bit to say we want to enable interrupts and the second bit to say we want the interrupt for timer one that'll generate interrupts and then we
18:5618 minutes, 56 secondsneed to write some code to handle the interrupts and so we can put an interrupt handler here right now there's no interrupt handle it's just set to zero but we
19:0419 minutes, 4 secondscould set that to uh irq and define that here and that'll be our interrupt handler and at the end of the interrupt
19:1119 minutes, 11 secondshandler we want to return from interrupt and then the only thing we really have to do in the interrupt handler is clear the interrupt and you know for this case
19:1919 minutes, 19 secondswe're only expecting interrupts for a timeout of timer one so we can read this timer 1 count or low that's probably the easiest way to clear
19:2619 minutes, 26 secondsthe interrupt and we really don't care what the value is we just need to read it to acknowledge the interrupt so we can use the bit instruction which will read it without doing anything with any
19:3419 minutes, 34 secondsof the registers but the thing i really want to do in this interrupt handler is actually just count the number of interrupts we get the basic plan here is just to have some
19:4319 minutes, 43 secondsvariable call it ticks and every time we get an interrupt every uh 10 milliseconds we'll increment ticks and then anywhere else and ticks is just
19:5219 minutes, 52 secondsa variable in memory and anywhere else in our program we can look at text to see you know essentially sort of what time it is or how many how many ticks have passed since the computer started up and
20:0020 minutesso ticks is just going to be some value in memory so we have to define it up here and we could just put it at address zero that's the beginning of memory so we'll
20:0820 minutes, 8 secondsjust say zero zero zero zero is is the address for for this ticks variable um although if we just say zero zero that's our shorthand for saying address zero
20:1720 minutes, 17 secondsand some of the instructions will execute a little bit faster since it's a one byte address instead of two bytes but it means the same thing it's address zero in memory
20:2420 minutes, 24 secondsand of course if we do this what will happen is every time we get an interrupt every 10 milliseconds we'll increment ticks until
20:3220 minutes, 32 secondsticks reaches 255 and then it'll wrap around but it's actually pretty straightforward to make this a much bigger variable by using uh four different bytes so tix is in you know
20:4120 minutes, 41 secondsaddress zero in memory but text plus one is going to be in address one address two and address three and we could you know sort of piece all four of those
20:4920 minutes, 49 secondsbytes together to create a a single 32-bit number and with 32 bits you know we could store values up to 4.2 billion
20:5620 minutes, 56 secondswhich if we're counting you know 10 millisecond intervals you know that would let us count up to 42 million seconds which is
21:0421 minutes, 4 secondsyou know almost 500 days so with a 32-bit tick counter like this we could keep track of intervals of up to almost 500 days which uh you know
21:1321 minutes, 13 secondsseems like more than enough for a breadboard computer and the way we do that is after we increment ticks we see if it rolled over we see if it if it equals zero and if it doesn't equal zero
21:2121 minutes, 21 secondsthen we exit our interrupt handler because we've successfully incremented it but it does equal zero then that means it rolled over and so what we'll do is we'll increment text plus one
21:3021 minutes, 30 secondsthat means we incremented this it got to zero and so then we increment text plus one which is going to increment our next byte in our 32-bit uh word and then same
21:4021 minutes, 40 secondsdeal if that doesn't roll over we exit the interrupt handler but if it did roll over then we go on and increment the next byte that means this rolled over so
21:4821 minutes, 48 secondsnow we increment this byte and as long as i didn't roll over we'll exit the interrupt handler otherwise we'll increment the last byte
21:5821 minutes, 58 secondsand so we've initialized our timer uh and set it to trigger every 10 milliseconds and then every 10 milliseconds we're going to come into our irq handler here
22:0622 minutes, 6 secondsand we'll increment our text counter and it's a it's a 32-bit counter and you know most of the time when this irq is triggered
22:1422 minutes, 14 secondswe'll clear the interrupt we'll increment ticks and it's not going to roll over most of the time so we'll just branch down to end irq and exit so it's a very small interrupt handler that's
22:2222 minutes, 22 secondsnot going to create much of a performance penalty and i suppose one other thing we can do in our initialized timer here is initialize
22:2922 minutes, 29 secondsour text counter all four bytes of it two to zero so that way our counter starts out at zero
22:4022 minutes, 40 secondsand so what this lets us do is when we get up to our our program here you know we can sit in this loop and while we're sitting in this loop in the
22:4922 minutes, 49 secondsbackground that tick counter is just going to keep incrementing every 10 milliseconds and so if we want to let's say toggle
22:5622 minutes, 56 secondsthe led on and off every 250 milliseconds all we need to do is just keep track of what that tick counter is and if it's
23:0323 minutes, 3 secondsincreased by 25 then we know that 250 milliseconds has passed and then we'll toggle the led so to do that i'll create another variable which tracks the toggle
23:1223 minutes, 12 secondstime and we can put that in memory page 0 as well and i'll put it at address 4 because remember ticks is at address 0 but it's
23:2023 minutes, 20 secondsalso at address one two and three because it's a four byte value so the next sort of memory address that's free is address four so we'll put our toggle
23:2723 minutes, 27 secondstime there and i'm just gonna keep track of one byte of toggle time since we're not trying to keep track of intervals that are longer than 256 ticks which would be uh i guess about two and a half
23:3623 minutes, 36 secondsseconds so one byte's enough let's initialize that toggle time to zero here and we'll just start it out at zero
23:4323 minutes, 43 secondsand then what we want to do in our loop is basically just compare the toggle time to the current time the current whatever ticks currently is because you know ticks is going to constantly be
23:5223 minutes, 52 secondsincreasing in the background so we just want to compare the toggle time to ticks and actually what we can do is just subtract them and see what the difference is and to do subtraction the
24:0024 minutes6502 you start out by setting the carry bit because it uses the carry bit as sort of an inverse of a borrow so we always start out by setting that
24:0824 minutes, 8 secondsand then we'll load ticks whatever that happens to be at the moment and we'll subtract the toggle time from that and that'll tell us how many ticks have
24:1724 minutes, 17 secondspassed since the last time toggle time was set and then that difference is going to be in the accumulator so we can just do a compare to compare it to
24:2524 minutes, 25 secondsyou know whatever value we want so we compare to 25 and that'll see if 250 milliseconds have elapsed and if 250
24:3224 minutes, 32 secondsmilliseconds or more have elapsed then the carry bit will be set so if the carry bit is not set then we can just branch of carry clear back to loop and
24:4024 minutes, 40 secondscheck again because ticks is going to be constantly updating otherwise we'll drop down here and what we want to do is basically just toggle the led and in
24:4824 minutes, 48 secondsthis case we can't just do the increment decrement because we don't know if the led is on or off we want to toggle it so what we can do is just xor the led bit
24:5524 minutes, 55 secondsby one and that'll toggle it so we'll xor whatever's on port a with one and that'll flip the bit in that one bit
25:0325 minutes, 3 secondsposition and then write that back out to port and that'll toggle the led and then one other thing we have to do is we have to
25:1125 minutes, 11 secondskeep track of the current toggle time so we just toggled the led so let's load up the low order byte for ticks and store that as our new toggle time
25:2025 minutes, 20 secondsand then we'll go back up to the top of our loop and we'll now be checking ticks against the the updated toggle time and see if another 250 milliseconds have
25:2825 minutes, 28 secondselapsed and just keep going through that process so let's save this and give it a try
25:3725 minutes, 37 secondsthere we go put that in reset and of course it's not working
25:4525 minutes, 45 secondsand i think what we're missing is we enable interrupts here on the 6522 to tell it to send interrupts but we haven't enabled them on the
25:5325 minutes, 53 secondsprocessor so there's the clear interrupt inhibit instruction which enables interrupts so let's uh enable that
26:0126 minutes, 1 secondand give that a try
26:0326 minutes, 3 seconds[Applause]
26:0726 minutes, 7 secondsall right let's try this again and there we go so it's blinking and it looks like that's probably toggling every 250 milliseconds we want to verify
26:1726 minutes, 17 secondsthat we could measure by hooking an oscilloscope up so let's do that and so there it is and it's toggling every 250 milliseconds so the uh the
26:2526 minutes, 25 secondsentire cycle is 500 milliseconds or twice per second and the frequency it's showing us is about two hertz so that all checks out
26:3426 minutes, 34 secondsso this obviously has a huge advantage that we can you know basically wait for any arbitrary amount of time here you know we're literally just
26:4226 minutes, 42 secondslooking for 250 milliseconds and you know we could change this to whatever time we wanted if we wanted a much longer time you know we might need to do a 16-bit comparison but that's certainly
26:4926 minutes, 49 secondsdoable and it's also fairly straightforward to have the processor do other stuff at the same time and just kind of demonstrate that what i
26:5726 minutes, 57 secondscould do is i could sort of refactor this a little bit change this to a sort of an update led subroutine and the subroutine will do basically the same
27:0527 minutes, 5 secondsthing it's when you call a subroutine it will check the current time the current ticks counter and versus the last time the led was
27:1327 minutes, 13 secondstoggled and see if it's been at least 250 milliseconds then toggle the led again and record the new toggle time and then return from the subroutine
27:2127 minutes, 21 secondsand then that way the way we could write our program is we could have just a main loop for our program like this and then in that loop we just call this
27:3027 minutes, 30 secondsupdate led routine and of course we could do all sorts of other stuff in this main loop as well as
27:3727 minutes, 37 secondslong as we call that update led subroutine every so often and everything will be fine and of course our ticks counter is is ticking away in the background and other subroutines could
27:4627 minutes, 46 secondsuse that for other things and and so on so you can see this technique provides quite a bit of flexibility so now that we've got our led flashing at whatever
27:5427 minutes, 54 secondsweight rate we would like it to flash at we could you know do some other things with the computer and you know perhaps have something that we put out on the display that
28:0228 minutes, 2 secondsupdates periodically in addition to the led so just as kind of a demonstration of that i've pulled in some of the lcd
28:0928 minutes, 9 secondsroutines that i've written in previous videos that you can go back and look at and i've got a new function here called
28:1728 minutes, 17 secondsupdate lcd and it's basically doing the same thing that we just saw with the update led which is it's looking at the the ticks the global text counter
28:2628 minutes, 26 secondsand comparing it to this lcd time variable which is just a new variable i have that's keeping track of the last time the lcd was updated
28:3328 minutes, 33 secondsand it's comparing it to 100 in decimal so that's going to be one second so it's going to update the lcd every second so if if it hasn't reached one second then
28:4228 minutes, 42 secondsit skips lcd that jumps down here and returns from the subroutine but otherwise we we do all this stuff and basically what i'm doing is i'm taking
28:5028 minutes, 50 secondsthe tix value and text plus one so the lower 16 bits of ticks and putting that into this value which
28:5828 minutes, 58 secondsis used by print num and again you can check out a previous video on printing a 16-bit decimal number to the lcd
29:0629 minutes, 6 secondsbut that's basically what we're doing is we're printing the tix value whatever it happens to be or at least the lower 16 bits of it we're printing that out to
29:1329 minutes, 13 secondsthe lcd and so we store that so that's the first thing we do is we store the current text value and then we clear the display and we
29:2129 minutes, 21 secondsprint that number and then here we're loading ticks and storing that as lcd time so that's just recording the last time that we updated the lcd and that's what we're using up
29:2829 minutes, 28 secondshere for comparison as well so this should look very familiar to the update led routine that we just wrote it's just that instead of these
29:3629 minutes, 36 secondsthree lines where we toggle the led we've got these lines here where we print out the current text value
29:4529 minutes, 45 secondswhatever that happens to be and if we go up to our main loop it's pretty simple we just sit in a loop and update the led update the lcd update the
29:5329 minutes, 53 secondsled update the lcd and then each of these routines is sort of responsible figuring out if it's time to update so update leds can update every 250
30:0130 minutes, 1 secondmilliseconds it'll talk to the led and the lcd will update every one second
30:0930 minutes, 9 secondsif we want to take a look at what that looks like i've got that program in here so we'll go ahead and reset and the led is flashing and here you see the lcd updating and
30:1830 minutes, 18 secondsit's updating every second and it's printing out the current tix value which is you know incrementing every 10 milliseconds so 100 times a second and since it's printing the current text
30:2730 minutes, 27 secondsvalue right after it rolls past each 100 ticks we see it appearing to just count by hundreds so anyway hopefully you found that interesting to see how programmable
30:3530 minutes, 35 secondstimers are used by a computer and some of the different things that they make possible so as always you know thanks to all my patrons for helping make this video possible and all the videos on my
30:4430 minutes, 44 secondschannel possible and remember if you're interested in trying any of this stuff yourself check out my website eater.net 6502 you can
30:5330 minutes, 53 secondsfind all the details on how the 6502 computer works and and build your own

Sync to video time
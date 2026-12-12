Chapter 1: Processor Interrupt Review
0:000 secondsin a previous video i talked about processor interrupts and the difference between the non-maskable interrupt and the normal interrupt request line here on pin 4 of the 6502 processor
0:099 secondsand the way it works right now is when i press this button the interrupt request line is pulled low and that causes the processor to finish executing whatever instruction it's on
0:1717 secondsand then immediately jump to the interrupt handler right now that interrupt handler just increments a counter and then exits and returns from the interrupt and then the rest of the
0:2626 secondsprogram is just a loop that prints that counter to the screen here problem is that when i press the button the interrupt handler runs and increments the counter so quickly that
0:3333 secondsas soon as it increments it i'm still pressing the button so it goes right back into the interrupt panel or increments it again that's why when i press the button the
0:4040 secondscounter is incremented a bunch of times it's so fast that no matter how quickly i press the button even if that button is pressed for just the shortest split second the interrupt
0:4949 secondshandler will still run hundreds of times so this video i'm going to look at how to use this 6522 versatile interface adapter chip here to
0:5656 secondsprovide a little bit more control over how interrupts are generated and handled and remember if you want to follow along with this video or any of the other videos in this series on the spacex
Chapter 2: 6522 Versatile Interface
1:041 minute, 4 seconds6502 computer head over to my website at eater.net 6502 for more information and kits that include everything that you need to
1:121 minute, 12 secondsfollow along now so far the way we've used the 6522 versatile interface adapter here is really just for input and output on
1:191 minute, 19 secondsthe 16 data pins that it provides down here and mostly we really just use it for output to the lcd module remember the way that
1:271 minute, 27 secondsit works if we look at the pinout for it there are essentially two 8-bit ports so there's you know port a
1:341 minute, 34 seconds0-7 port b 0-7 and those 16 bits we can control programmatically and we can either read or write to them from our
1:421 minute, 42 secondsprogram and the way that we've been outputting data to those ports is just you know writing to these registers that
1:501 minute, 50 secondsare in the 6522 so register 0 and register one are for the you know output or input register for b and a um and so those correspond to
1:591 minute, 59 secondsthese you know the two eight bit ports here that we've been connecting to now we can also set the data direction for each bit so there's a data direction register for b
2:072 minutes, 7 secondsand a on registers two and three and we've been setting those in order to control whether these bits are either input or output
2:152 minutes, 15 secondsand then our you know our address decode logic is set up here so that these registers you know zero through f actually appear
2:222 minutes, 22 secondsto the the cpu at addresses six zero zero zero through six zero zero f in hex so if we go up to the top of our program here we
Chapter 3: Interrupt Registers
2:302 minutes, 30 secondscan actually see we've got that defined if we go all the way up here we've got port b at six zero zero zero
2:382 minutes, 38 secondswe've got port a at six zero zero one we've got the data direction register for port b at six zero zero two data direction register for port a at six zero zero three
2:462 minutes, 46 secondsthat corresponds to these first four registers here in the data sheet for the 6522 and then here for example you can see we're actually storing something or writing out to
2:552 minutes, 55 secondsto the ddrb we're setting the data direction register b here we're setting the data direction register a so so this is how we output data to to
3:023 minutes, 2 secondsthose registers so that's these first four registers but there are a bunch of other registers you can see here to perform other functions on the 6522 processor
3:103 minutes, 10 secondsand that includes a couple registers here for interrupts and that's because we can use the 6522 interface chip to generate various types
3:183 minutes, 18 secondsof interrupts and interface with the 6502 processor in order to to make it easy to handle those interrupts and understand how that works we can
3:273 minutes, 27 secondsactually flip over to page 25 here of the 6522 data sheet and there's a description of interrupt
Chapter 4: Interrupt Flag Register
3:343 minutes, 34 secondsoperation and it talks about the interrupt flag register talks about the interrupt enable register ier and it talks about the irq
3:413 minutes, 41 secondspin and how all of those work for for interrupts and you know you can you can kind of read through this for maybe a more complete understanding of how this works
3:503 minutes, 50 secondsbut basically um the the way it works is we've got this irq pin and and that irq pin is really it's it's pin
3:573 minutes, 57 seconds21 on the 6522 chip and we the 6522 when it generates an interrupt it'll it'll use that pin to
4:054 minutes, 5 secondssignal that interrupt to the 6502 processor so basically what we want to do is really just connect that pin up to
4:114 minutes, 11 secondsthe the interrupt pin of the processor so we connect pin 21 here the irq pin of the 6522 adapter
4:214 minutes, 21 secondsto pin 4 there of the processor which is the irq or interrupt request line so this will allow the 6522 to signal the 6502
4:304 minutes, 30 secondsprocessor when there's an interrupt and that'll cause our interrupt handler code to run but then we'll have to figure out what caused that interrupt so if you look
4:374 minutes, 37 secondsback at the interrupt operation for the 6522 it also talks about these other flags registers and so forth and so if we look here there's an
4:464 minutes, 46 secondsinterrupt flag register that we can read it's a you know address d which in our case would be 600d we can read this flag register and it
4:544 minutes, 54 secondswill tell us what caused the interrupt so so when the 6522 you know whatever however it's configured some kind of thing that that creates an
5:025 minutes, 2 secondsinterrupt happens it'll signal an interrupt here well then the processor can then read this interrupt flag register to see what caused the interrupt
5:105 minutes, 10 secondsand you can see there's a bunch of different uh types of things that could cause the interrupt there's some timers that we could configure there's a shift register
5:175 minutes, 17 secondsfunctionality if you're reading serial data in here there's an interrupt that will trigger when when the shift register fills up
5:255 minutes, 25 secondsand there's more data to read so there's a bunch of different functionality that's supported you can read through the whole 6522 data sheet to learn more about that stuff but there
5:345 minutes, 34 secondsare also these four bits for ca1 ca2 cb1 and cb2 and those actually correspond directly to
5:415 minutes, 41 secondspins on the 6522 so we've been looking at this port a port b these 16 bits here but there's also
5:495 minutes, 49 secondscb1 cb2 ca1 and ca2 which are just four more pins that we could use and in
5:565 minutes, 56 secondsin the case of these four pins we can actually have interrupts fire when the the data level changes on those pins
6:046 minutes, 4 secondsso for example if we wanted an interrupt when we pushed this button we could hook the button up to the ca1 pin which is this pin
6:116 minutes, 11 secondsright here and so when we push this button ca1 will uh in this case let's see it'll go low and there's a way for us to configure
6:196 minutes, 19 secondsthe 6522 so that when the ca1 pin goes low then we'll we'll trigger an interrupt and the ca1
6:266 minutes, 26 secondsbit in the interrupt flag register will be set to tell us that's what triggered the interrupt so that's how this flags register works is when you get an interrupt you read this flag register and you can figure
6:356 minutes, 35 secondsout what caused the the interrupt just by looking at which bit is set but there's a couple other things we need to do in order to set this up so
Chapter 5: Interrupt Enable Register
6:426 minutes, 42 secondsthe interrupt flag register will tell us what caused the interrupt but we actually need to enable that interrupt first and there's another register for that which is the
6:506 minutes, 50 secondsinterrupt enable register which is very similar so it's got the same uh same interrupts uh well if you ignore
6:586 minutes, 58 secondsthat first bit for for the moment it's got the timer interrupts the cb1 cb2 the shift register ca1 ca2 so this
7:057 minutes, 5 secondsinterrupt enable register looks very similar to the interrupt flag register it's just that the way this works is we write to this register to tell it that we want to enable
7:147 minutes, 14 secondsuh the particular interrupt so if we want to receive this ca1 interrupt so we want to interrupt when this pin transitions then we have to enable that by writing
7:227 minutes, 22 secondsinto this interrupt enable register and the way that works is this first bit is a set or clear bit so if we want to enable the reg enable
7:317 minutes, 31 secondsthe interrupt or set the interrupt then we'd have that bit set to a one and then we'd also set the interrupt that we want to enable to a one so the ca1 we'd set that
7:417 minutes, 41 secondsto a one so we'd set those two bits to a ones and write to this interrupt enable register and that will enable the interrupt for the ca1 pin
7:487 minutes, 48 secondsand then i guess if we wanted to disable it then we'd set this to a zero and then set this to a one and write it again and that would disable it so let's actually go ahead and do that
7:567 minutes, 56 secondsin the code here because we'll want to initialize that at the at the top of our program here so let me actually create a couple aliases here for those additional
8:048 minutes, 4 secondsregisters that we're going to be talking to so we have the interrupt flags register and that's at 600d right because the register d here is the
8:128 minutes, 12 secondsinterrupt flag register and then the interrupt enable register is 600 e all right so that's 600 e is the interrupt enable register
8:218 minutes, 21 secondsand then at the top of the program here we want to initialize the interrupt enable register to enable interrupts from that ca1 pin so
8:298 minutes, 29 secondsload a value of 82 hex and store that into the interrupt enable register so we look at the interrupt enable register so 8 2
8:378 minutes, 37 secondsso the 8 will be for this nibble here so the eight will be we'll set the set bit so that that'll be set and then the two
8:458 minutes, 45 secondsuh will set the second bit here ca1 so eight two will set uh set the interrupt enable for the ca1 pin so once this interrupt is
8:548 minutes, 54 secondsenabled then we should start receiving interrupts when when we push this button that will cause the the processor to generate an interrupt well there is
9:039 minutes, 3 secondsactually one other configuration thing that we can do because ca1 what that says is it has says uh you know that's going to activate
9:119 minutes, 11 secondsan interrupt on a ca1 active edge but it doesn't say whether that active edge is a transition from low to high or a
9:199 minutes, 19 secondstransition from high to low you know both of those would be considered edges of a waveform or signal and it doesn't actually say which one in our case we want it to be a negative
9:289 minutes, 28 secondsgoing edge because right now this ca1 pin is tied high through this resistor it's tied to 5 volts and when we push the button it'll
Chapter 6: Peripheral Control Register
9:369 minutes, 36 secondsconnect it to ground so pushing the button will transition it low but it turns out we can in fact configure that because
9:439 minutes, 43 secondsthere's this other register here the peripheral control register that gives us the ability to to control that so if we look at the definition here for the
9:519 minutes, 51 secondsperipheral control register you can see it's got uh you know cb2 control cb1 control ca2 control and ca1 control
9:599 minutes, 59 secondsand these are used for setting up the the mode or you know the operation mode for those ca1 ca2 cb1 cb2
10:0610 minutes, 6 secondsthings that we would receive interrupts for and in our case we're hooked up to ca1 so there's one bit that allows us to control it if we look at how that's defined ca1
10:1610 minutes, 16 secondsinterrupt control you know if we set that bit to a zero we get a negative active edge if we set it to a one then it's a positive active edge and it
10:2310 minutes, 23 secondsjust says you know which which type of edge is generating the interrupt in our case we want a negative active edge so we want to make sure
10:3010 minutes, 30 secondsthat this bit zero in the peripheral control register is set to a zero to ensure that we're getting the interrupt at the right time when we push the button not when we
10:3810 minutes, 38 secondsrelease the button and the way this works it works the same for ca1 and cb2 or excuse me for ca1 and cb 1. for
10:4610 minutes, 46 secondsca2 and cb2 it works a little bit differently you can do the same thing so you can see both of these have a little bit more uh
10:5310 minutes, 53 secondsmore options to them you got three bits but you kind of do the same thing because there's a negative active edge if you set them all to zero there's a
11:0211 minutes, 2 secondspositive active edge if you set zero one zero there's also the sort of independent version which you can sort of read the note it works very similarly but
11:0911 minutes, 9 secondsthe way you clear the interrupt is a little bit different you can also use it uh if you're using this handshake option which is described in the datasheet
11:1711 minutes, 17 secondsa little bit more detail or you can also use the use those those extra pins as just output pins so you could set the pin to low or you could set the pin to high
11:2611 minutes, 26 secondsand it would just work as an output pin so you get a little bit more flexibility with two of those pins but in our case we're just interested in in having an interrupt trigger when we push the
11:3411 minutes, 34 secondsbutton so we want to set our ca1 control line or control bit to zero and the rest of these we don't really care about so i'll
11:4211 minutes, 42 secondsjust write a zero to to the whole peripheral control register and leave it at that so the peripheral control register is
11:5011 minutes, 50 secondsuh address c so go ahead and define that here for our control register is c
11:5811 minutes, 58 secondsand we'll just write a zero to it and it may actually default to that this may not be necessary but seems like a good practice just to make sure it's set the way we expect it to be
12:0712 minutes, 7 secondsokay so we've set the interrupt enable register here so that we're receiving interrupts when the ca1 line transitions and we've
12:1512 minutes, 15 secondsset the peripheral control register so that happens when it transitions to a low state so at this point you know once we update the program of
Chapter 7: Clearing Interrupts
12:2312 minutes, 23 secondscourse when we push the button that should cause the processor to generate an interrupt and we'll have our interrupt handler that increments a counter just like
12:3112 minutes, 31 secondswe've been doing before but now what we need to do is the thing that we couldn't do before which is clear the interrupt so before the problem was
12:3912 minutes, 39 secondsum you know when i push this button the interrupt line would go low because it was directly connected to it but then that interrupt would keep firing because as soon as the interrupt
12:4712 minutes, 47 secondsincremented the counter it would you know return from the interrupt routine and then say oh wait there's still an interrupt because the button is still pushed and we go back and increment the counter again and
12:5512 minutes, 55 secondsagain and again because you know essentially the interrupt was triggered any time the button was was depressed not just at the moment where it transitioned low
13:0313 minutes, 3 secondsso that's the thing that we're getting out of this right because we have that ability to detect that low going edge and only the fire the interrupt then but
13:1013 minutes, 10 secondsthen what happens is once it's once it goes low the 6522 will will transition the interrupt request line
13:1813 minutes, 18 secondslow to signal there's an interrupt the processor will then go into the interrupt handler routine but the processor needs to tell the 6522 okay i've handled that
13:2613 minutes, 26 secondsinterrupt you can you can release the interrupt request line and let me kind of get on with with business and so to do that uh there's a
13:3413 minutes, 34 secondsdescription here that tells you how to clear each interrupt so in our case the ca1 active edge
13:4113 minutes, 41 secondsinterrupt is set uh when that active edge transition happens and it says it's cleared by reading or writing to the output register a
13:5013 minutes, 50 secondsso the idea is that if if this pin uh the ca1 pin transitions the way you clear that
13:5813 minutes, 58 secondsinterrupt is actually by reading port a which is these first eight bits here and i think the idea there is that if you had a you know eight bits of data
14:0614 minutes, 6 secondsgoing into port a you might have them uh you know sort of ordered together and hooked into this pin here so that if any of them uh if any of them changed
14:1314 minutes, 13 secondsyou you would have some way of detecting that so you could have a you know like a bunch of buttons you could have them all sort of ored together and sent into into
14:2014 minutes, 20 secondsthis pa1 pin here but then each individual button would go into a different bit of port a and then when you press any of the buttons it would trigger the
14:2814 minutes, 28 secondsinterrupt but then when you read port a you could figure out okay which button was pressed so i think that's why it's designed this way but in any event the thing you do to clear the interrupt is reading
14:3714 minutes, 37 secondsport a so if we go back down to our interrupt handler routine here this is what's going to happen when when the interrupt happens we increment our
14:4514 minutes, 45 secondscounter and then if it rolled over we increment the next byte of the counter and then we exit the interrupt routine so the so the change we need to make
14:5314 minutes, 53 secondshere is we need to clear the interrupt before we exit the interrupt routine so we do that right here and really we could do a load a
15:0315 minutes, 3 secondsport a and that that'll do a read of port a and reading port a is is the thing that will clear the interrupt i don't necessarily want to do a load a
15:1215 minutes, 12 secondsbecause if we did that we would have to you know push a onto the stack and then pull a off the stack before we
15:2015 minutes, 20 secondsreturn for the interrupt because we can't we can't just overwrite the a register inside the interrupt because we don't know when the interrupt is going to get called so we could do something like this
15:2815 minutes, 28 secondsanother thing you can do is oops use the bit command which does a bit test of port a so what that'll do is it'll do
15:3715 minutes, 37 secondsa read of port a and that'll do a comparison and set some of the fl the processor flags when you uh when an interrupt is called
15:4515 minutes, 45 secondsand and when you return from an interrupt the processor will automatically push the flags onto the register and pull them off the register so by doing this we are overwriting some of the processor
15:5315 minutes, 53 secondsflags but that's okay because they'll be restored when we return from the interrupt so this just is a little bit of a shortcut so we don't have to worry about overwriting the a register but this will
16:0216 minutes, 2 secondsdo a read of port a you know and reading port a is is the thing is going to clear our interrupt so those are really all the changes we need to make so i'll go ahead
16:1016 minutes, 10 secondsand save this run the assembler and we'll get the eeprom into the programmer here and go ahead
16:1916 minutes, 19 secondsand program it there we go and let's uh give it a try put the prom back in
16:2616 minutes, 26 secondspower up and reset so there we are at zero and so now when i push the button it should cause an interrupt but then the interrupt should be cleared and we shouldn't get subsequent
16:3316 minutes, 33 secondsinterrupts because there's there should only be one uh negative going edge and there we go we've got one interrupt two three well we got a few
16:4116 minutes, 41 secondsbut i think that we got a few because the switch is bouncing right because we we aren't we there's no debouncing circuit in here so when i push the the
16:4916 minutes, 49 secondsswitch the contacts might bounce and each you know each little bounce is going to cause a negative going edge and it's going to count every one of them
16:5616 minutes, 56 secondsso if i'm careful i can have it count by ones but every now and then i get
17:0317 minutes, 3 secondsa few extra counts in there and there's actually you know a few solutions to that um one solution would be you know proper debouncing hardware uh
Chapter 8: Software Debouncing
17:1217 minutes, 12 secondswhich i've talked about in previous videos and you can check out the video where i do that with a 555 timer
17:2017 minutes, 20 secondsanother possible way to do this is actually do it sort of in software where we could add a delay before we reset the interrupt to allow
17:2817 minutes, 28 secondsthat bouncing to sort of settle down so what i'm thinking in terms of like a just a sort of quick and dirty way of doing some
17:3517 minutes, 35 secondssoftware debouncing would be to add a delay here before we reset the interrupt so the interrupt is triggered we increment our counter
17:4317 minutes, 43 secondsand the problem is that we reset the interrupt so that then if the switch continues to bounce we're going to get further interrupts but if we put a
17:5017 minutes, 50 secondsyou know a delay in here then what would happen is we increment our counter the interrupt is still sort of asserted we're still in the interrupt
17:5817 minutes, 58 secondshandler routine if we you know sit around for a little bit of a delay then any switch bouncing would presumably happen during that delay period
18:0618 minutes, 6 secondsthen we reset the interrupt and return from the interrupt handler well hopefully in that case we won't get that that bouncing
18:1418 minutes, 14 secondsso to create a delay what i can do is just write a loop so essentially i'll just load a you know a big value into the x register and then and then basically just count
18:2218 minutes, 22 secondsdown to zero so decrement the x register and then do a branch if not equal which will you know test the previous decrement
18:2918 minutes, 29 secondsagainst zero and if it's not zero then we can stay in in a loop so i can branch to a
18:3618 minutes, 36 secondsdelay and then delay could be right here so
18:4218 minutes, 42 secondshere we go so we start with ff so 255 we decrement if we're not at zero then we jump back up to delay we decrement
18:5018 minutes, 50 secondsagain and we just keep sitting in this loop until we decrement x all the way to zero and then we exit the loop so that'll that'll cause a little bit of delay if we want a longer delay we can
18:5818 minutes, 58 secondsput another loop outside of this loop so we can load y with a large value as well
19:0619 minutes, 6 secondsand then when we're sort of done with this inner loop then we can decrement y and as long as that's not zero
19:1219 minutes, 12 secondswe can jump back up to this delay and this will essentially give us two loops counting from zero to 255 and that and that should create a
19:2119 minutes, 21 secondspretty decent delay that should absorb any of the switch bouncing in fact if anything it might be a bit long but yeah we can see how it behaves yeah the obvious downside to this of course is that we
19:2919 minutes, 29 secondshave this big delay in our interrupt handler so anytime we handle an interrupt we have this giant delay in here so that's not necessarily ideal
19:3719 minutes, 37 secondsso i'm just kind of showing you this is an example you know it might be better to to handle the switch bouncing in hardware or or handle it in a more
19:4519 minutes, 45 secondssophisticated way in software or something like that but but this should work um i guess the one thing we need to worry about here is we're now we're using the x and y registers we need to make sure that when
19:5319 minutes, 53 secondswe return from our interrupt handler we put those those x and y registers back the way we found them so what we could do here is when we
20:0220 minutes, 2 secondsenter the interrupt handler we can well we can't push x and y onto the stack directly but we can push the a register so we can push
20:0920 minutes, 9 secondsa and we can transfer x to a push a again so this is pushing x transfer
20:1620 minutes, 16 secondsy to a and push a again so here we're pushing a here we're pushing x
20:2420 minutes, 24 secondshere we're pushing y and so when we return we need to do that in the reverse order so we need to
20:3220 minutes, 32 secondstransfer a to y so we're going to pull a transfer that into y so we're pulling essentially pulling y off the stack
20:3920 minutes, 39 secondspull a transfer a to x and now we're pulling x off the stack and then finally just pull a off the stack to put the a register back the way
20:4720 minutes, 47 secondswe found it so we need to do we need to do this stuff to make sure that the x and y registers are back the way we found them so that we can use them here
20:5520 minutes, 55 secondsand also the a register because we need to use the a register in order to do this stack operation so with all of that done that should
21:0321 minutes, 3 secondsgive us some you know sort of hacky uh software debouncing so let's go ahead and assemble that again i'll write that program to the
Chapter 9: Final System Testing
21:1121 minutes, 11 secondseeprom again now let's put the problem back in reset here
21:2121 minutes, 21 secondsand uh i don't know if you can tell i can definitely tell it's uh it's very slow it feels feels kind of laggy almost because
21:2921 minutes, 29 secondsit's sitting in that loop in the interrupt handler so when i push the button yeah it's a it's a noticeable delay from
21:3621 minutes, 36 secondswhen i push the button to when it increments and that's because it's in that loop in that interrupt handler waiting for any switch bounce or whatever to
21:4421 minutes, 44 secondsto subside and the display is not going to update even though it increments the counter immediately the display won't update because we're just inside that loop in the interrupt handler
21:5121 minutes, 51 secondsso you know we have to get out of the interrupt before anything else can happen so that's why this is maybe not the
21:5821 minutes, 58 secondsthe best solution but it might be good enough certainly if we you know trim those timers down a bit i you know made them pretty long
22:0622 minutes, 6 secondsbut we could probably find a happy medium if we trim that down a little bit so that it feels responsive and if we're not doing anything else with the processor maybe maybe it's fine
22:1622 minutes, 16 secondsso one thing i didn't mention was if we look back at what we're doing the program here the interrupt is getting triggered we're pushing much stuff on the stack we're
22:2422 minutes, 24 secondsincrementing our counter we're sitting in this delay for a little while and then we're clearing the interrupt by reading from port a and then we put everything back on the
22:3222 minutes, 32 secondsstack and return from the interrupt but what i'm not mentioning is this interrupt flag register so remember this interrupt flag register we could read this and it would tell us
22:4022 minutes, 40 secondswhich thing caused the interrupt so in our case it would be the ca1 bit would be set and also the irq bit would be set to tell us that something had triggered an
22:4822 minutes, 48 secondsinterrupt but i'm not actually reading this in the interrupt handler and that's because in this case i really don't need to you know i set up my interrupt enable register to just trigger an interrupt on
22:5722 minutes, 57 secondsthat one bit that's ca1 bit so i know that if i get an interrupt the only thing that could cause it is ca1 so i don't really need to read the interrupt flag register to figure
23:0523 minutes, 5 secondsout what caused the interrupt because there's only one thing that could cause it but in a more complex system we might need to do that so a couple scenarios one scenario would
23:1323 minutes, 13 secondsbe if we have multiple 65 22s we could have you know many many inputs coming in and other things going on and instead of having a single connection like
23:2223 minutes, 22 secondswe do here going into the interrupt request line we could have these uh you know anded together in some way so that the single interrupt request for
23:2923 minutes, 29 secondsthe processor could be triggered by by any of a number of these 6522 chips in that case we need to read the interrupt flag register from each of
23:3723 minutes, 37 secondsthem to figure out which one uh you know caused the interrupt and that's where this irq bit at the top is is very useful because you can you actually do that bit compare
23:4523 minutes, 45 secondsoperator that i talked about and that will load this top bit into one of the processor flags and so you very quickly figure out where the interrupt came from but even in this
23:5323 minutes, 53 secondscase where we have a single chip you know the interrupt still could be caused by multiple sources you know in our case we know it's not because we only have one thing enabled that will cause it but you know
24:0224 minutes, 2 secondsif we had some timer set up or some other things then we would need to read this interrupt flag register to figure out what actually triggered the particular interrupt that we're handling
24:0924 minutes, 9 secondsand perhaps in a future video i can i can talk more about how these timers work to to show a more concrete example of that but hopefully this gives you a sense of
24:1824 minutes, 18 secondshow the 6522 chip here can can be used to to have an interrupt coming in and and forward that interrupt to the processor in a way that the processor
24:2624 minutes, 26 secondscan then service it when it gets a chance to run its interrupt service routine and then clear that interrupt and also you know show a little bit about how we can use a delay loop
24:3524 minutes, 35 secondsto to do a little bit of debouncing but again you might want to do that in hardware so it's not quite as as laggy or you might want to update the the timer to be a little bit tighter
24:4324 minutes, 43 secondsthere's there's a bunch of things you could do to sort of improve on this you might also want to you know if you if you're you know doing this project at home you might want to try
24:5024 minutes, 50 secondsadding a several buttons and not just hooking them up through the ca1 bit but also hooking them individually up to
24:5824 minutes, 58 secondsyou know individual inputs here and then you could you know perhaps diode or them together into the uh into so they all trigger the interrupt
25:0525 minutes, 5 secondsanyway hopefully this gives you gives you some ideas of where to go from here because remember if you do want to try any of this at home you can get more information on parts and
25:1325 minutes, 13 secondskits and everything over at my website eater.net 6502 and of course as always i want to thank all my patrons who help support these
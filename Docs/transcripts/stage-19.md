Chapter 1: Introduction to series
0:000 secondsgot a nine volt battery here and if I hook it up to my multimeter here to measure the voltage you can see it's about 9.6 volts but let's say that I
0:088 secondsneed a higher voltage of the net for some reason well I could hook up a second nine volt battery in series and that would give me a higher voltage
0:1515 secondslet's say I want a higher voltage but I don't want to use a second battery is there some way to do that well here's a one microfarad capacitor
0:2323 secondsand if I put the capacitor across the battery like this it'll charge up the capacitor and so now this capacitor is charged with 9 volts if I put this in
0:3232 secondsseries just like I put the other nine volt battery in series with the first nine volt battery I get a higher voltage almost 18 volts
0:3939 secondsof course as the capacitor discharges the voltage is going to drop and I can move the capacitor back charge it up again
0:4747 secondsthen put it in series and the voltage will jump up again but of course again it's going to drop and when I take the capacitor out of the
0:5555 secondscircuit to recharge it the voltage also drops because I'm breaking the circuit when I take the capacitor out so what I want is a way to somehow keep
Chapter 2: Smoothing the output
1:031 minute, 3 secondsrecharging the capacitor and putting it in series with the battery but also keep the output from dropping to zero well what I can do is add another capacitor
1:121 minute, 12 secondsacross the output here like this that way when I take the first capacitor and I put it in series
1:201 minute, 20 secondsnot only does it produce an output voltage here but it also charges the second capacitor so now when I remove the first capacitor you can see the
1:281 minute, 28 secondsvoltage doesn't actually drop to zero and that gives me some time to charge the capacitor put it back in series the voltage will jump up
1:371 minute, 37 secondsI can go ahead and then charge the capacitor again the voltage doesn't drop to zero put it back in the voltage jumps up
1:441 minute, 44 secondsagain and so now what I need is just to find a way to move the capacitor back and forth faster well here's something I came up with that will help make that easier I've got a capacitor connected to
Chapter 3: The charge pump concept
1:531 minute, 53 secondsa switch like this and when the switch is in one position the capacitor both legs of the capacitor are connected to the blue wires and if I flip the switch to the other
2:012 minutes, 1 secondposition both legs of the capacitor are connected to the green wires and so if I put this in the circuit here I can connect the blue wires across the battery and I can connect the green
2:102 minutes, 10 secondswires in series with the circuit that way when the switch is flipped in One Direction the capacitor is charging through the blue wires and if I flip the
2:172 minutes, 17 secondsswitch to the other position the capacitor is now in series with the circuit and the voltage jumps up I switch it out of the circuit it charges
2:242 minutes, 24 secondsswitch it back in the voltage jumps up switch it out charge it put it in the circuit charge it put it
2:322 minutes, 32 secondsin the circuit and you see as I switch this faster and faster I can get the output voltage to remain
2:402 minutes, 40 secondsrelatively stable and so this sort of circuit is called a charge pump and I get a better picture of how this charge pump circuit works I've hooked it
2:482 minutes, 48 secondsup to an oscilloscope here and right now this second capacitor here is completely discharged and we're measuring zero volts across it the first capacitor
2:562 minutes, 56 secondsthough is connected up and is currently charging and if I go ahead and switch it into the circuit you see the voltage jumps up to about 9 volts if I switch it
3:043 minutes, 4 secondsout to recharge it and then switch it back into the circuit here you'll see it jumps up again charge it switch it in search it switch it in and as I switch
3:143 minutes, 14 secondsback and forth you can see I can keep it charged and keep it switching back and forth in and out of the circuit and the voltage stays more or less
3:223 minutes, 22 secondsaround you know what is this 5 10 15 around 18 volts or so if I'm continually flipping this switch and of course the
3:303 minutes, 30 secondsfaster I flip the switch the smoother if it doesn't come come out here the faster I flip that switch the
3:373 minutes, 37 secondssmoother it stays the smoother that voltage level will be and you can even imagine if I were flipping this switch hundreds of times per second which I'm
3:443 minutes, 44 secondsnot physically able to do the output voltage would be even smoother so how could we do that well this is an a stable 555 timer circuit and as you can
Chapter 4: Theoretical charge pump
3:533 minutes, 53 secondssee it's turning this led on and off rapidly and for more details on how this circuit works you can check out my video on 555 timers but if we hook a
4:004 minutesoscilloscope up to this you can see it's fluctuating between zero volts and about 9 volts on and off and of course the nice thing about this
4:084 minutes, 8 secondsis that we can adjust the the frequency you can either make it faster or slower and in fact we can make it as arbitrarily fast as we like
4:164 minutes, 16 secondshow do we take a signal that's fluctuating between zero volts and nine volts and turn that into something that looks like charging a capacitor across a
4:244 minutes, 24 secondsnine volt source and then putting that capacitor that's charged to 9 volts in series with 9 volts well there's a clever way to do it so imagine there
4:324 minutes, 32 secondsconsider the scenario first where we've got nine volts here and that nine volt signal is connected to a capacitor that we've somehow
4:404 minutes, 40 secondsalready charged to nine volts so this capacitor already has a nine volt charge on it somehow well if we have 9 volts here in series
4:484 minutes, 48 secondswith the nine volt charged capacitor then we're going to have 18 volts right here but of course that assumes that we've somehow figured out a way to
4:554 minutes, 55 secondscharge that capacitor so now let's look at the other half of the signal where we're at zero volts so if we have zero volts here and we connect that to the
5:025 minutes, 2 secondscapacitor then we can charge this capacitor as long as we feed in 9 volts from from our power source somewhere
5:115 minutes, 11 secondsso if we've got nine volts coming in here we've got zero volts connected here at the bottom of the capacitor then the capacitor is going to charge up to 9
5:185 minutes, 18 secondsvolts then when we get back into this scenario our capacitor is charged with 9 volts we put it in series with 9 volts and we get 18 volts here the problem
5:265 minutes, 26 secondsthough is if this is still connected to our 9 volt Source then current is going to want to flow from high voltage to low voltage and this capacitor is basically
5:345 minutes, 34 secondsjust going to discharge right into our battery but the clever thing we can do to prevent that is put a diode in here and the diode will prevent current from flowing from high voltage to low voltage
5:435 minutes, 43 secondsso that when we have our 9 volt signal coming in here and we put it in series with our nine volt charged capacitor we get 18 volts here and that 18 volts
5:515 minutes, 51 secondsisn't going to cause a current to flow into the battery and cause the capacitor to discharge immediately and over here if we have that same diode in our circuit then when we bring this to zero
6:006 minutesvolts down here as long as this capacitor is charged at some value below 9 volts then current is going to want to flow through this diode and charge the
6:086 minutes, 8 secondscapacitor up back up to 9 volts then when we switch it back over to this scenario we've got a nicely charged nine volt capacitor we put it in series with nine volts from our fluctuating signal
6:176 minutes, 17 secondsand that gives us 18 volts and of course I'm using round numbers here 9 volt batteries aren't exactly 9 volts the diode is going to introduce a drop nothing's 100 efficient but you get the
6:256 minutes, 25 secondsidea and so this scenario allows us to take a 0 and 9 volt fluctuating signal and turn it into an 18 volt and 9 volt
6:346 minutes, 34 secondsfluctuating signal flux rating between 9 volts and 18 volts it's not exactly what we want if we want a steady 18 volts but it's a step along the way so let's go
Chapter 5: Building the circuit
6:416 minutes, 41 secondsahead and try this out so I'll connect the output of the 555 timer to a capacitor and then the other side of that capacitor will go to our positive
6:496 minutes, 49 secondsvoltage through a diode then I'll hook the oscilloscope up again to look at the output of the 555 timer and then compare that to this node here between the
6:586 minutes, 58 secondscapacitor and the diode so that's this point here that's going to switch between 9 volts and 18 volts so now if I connect a battery I've got channel one here connected to
7:077 minutes, 7 secondsthe output of the 555 timer and you can see that switching between zero volts and 9 volts just like we expect but if I turn on Channel 2
7:157 minutes, 15 secondsI've got that connected to this node here between the capacitor and the diode and so that should be switching between 9 volts and 18 volts and if you look
7:237 minutes, 23 secondshere this little green icon indicates where zero volts is for channel two so if I can move that around so if I set that you know right to the the middle
7:327 minutes, 32 secondsthere you can see this is five volts per division so the bottom here is about 9 volts and then the top here is actually looks like closer to 15 volts but you
7:407 minutes, 40 secondsknow close enough so this is switching sort of nominally between 9 volts and 18 volts so we're getting that higher voltage at least intermittently at that point so now that we've got 18 volts at
7:487 minutes, 48 secondsleast some of the time and I'm going to keep saying 18 volts even though as we saw this is really closer to 15 volts because you know yeah the diode's going
7:557 minutes, 55 secondsto drop some voltage and the 555 timer isn't putting out exactly 9 volts here and so on but you know ignoring real world inefficiencies this will be
8:038 minutes, 3 secondsroughly double the supply voltage so uh yeah I'm more interested in talking about the theory um so anyway we've got 18 volts at least
Chapter 6: Stabilizing the output
8:108 minutes, 10 secondssome of the time so how do we turn this into a steady 18 volts well you know when I say 18 volts that's 18 volts relative to ground so if we
8:198 minutes, 19 secondsconnect this to a capacitor to ground this capacitor is going to get charged to 18 volts but of course then when this node switches to 9 volts this capacitor
8:288 minutes, 28 secondswhich is charged 18 volts here is going to want to discharge it'll want to discharge back down to 9 volts through this node effectively
8:358 minutes, 35 secondsmoving the charge from this capacitor into this capacitor or we can stop that with another diode right here into this diode we'll let this second capacitor
8:448 minutes, 44 secondshere charge up to 18 volts you know again assuming some theoretical perfect diode but then when it switches to 9 volts it won't let the capacitor
8:518 minutes, 51 secondsdischarge so this node here will remain relatively steady at that higher voltage level so let's give it a try we'll connect
8:588 minutes, 58 secondsthis diode and then the capacitor and the capacitor goes to ground like that so I'll reconnect this oscilloscope probe here that's looking
9:079 minutes, 7 secondsat this node that's switching between 18 volts and 9 volts then I'll connect a third probe to this new node here that's either going to be at 18 volts or at 18
9:169 minutes, 16 secondsvolts so if we connect the battery we've got our 555 timer output here switching between you know nominally zero volts
9:259 minutes, 25 secondsand nine volts looks more like 8 volts and then our other node here that's switching between 9 volts and 18 volts looks like it's actually getting up to about 15 volts and if we turn on Channel
9:339 minutes, 33 seconds3 which is our output we see it's a steady you know about 15 volts maybe a little bit less than the peak there because of that other diode drop and so
9:429 minutes, 42 secondswe've got our steady voltage here at this node here and we've approximately doubled our our battery voltage and I say it's a fairly steady voltage because
9:509 minutes, 50 secondsif we actually zoom in we switch this to AC coupling and change our scale you can see the capacitor charging and discharging
9:589 minutes, 58 secondscharging and discharging but this is maybe you know a quarter of a volt fluctuation which is is probably good enough for a lot of applications
10:0610 minutes, 6 secondsso that's cool that we can almost double a voltage source but what if we want even more voltage well I've redrawn what we've got so far and we've got this signal that's switching between zero
Chapter 7: Multi-stage voltage boosting
10:1410 minutes, 14 secondsvolts and nine volts and when it's zero volts this capacitor charges up to 9 volts and then when we switch here we
10:2110 minutes, 21 secondsput that 9 volt charge capacitor in series with another 9 volts and get 18 volts that 18 volts then charges the second
10:2910 minutes, 29 secondscapacitor then when we switch back to zero volts here to recharge the first capacitor this second capacitor stays charged at 18 volts but what if at the
10:3710 minutes, 37 secondssame time we switch this down here to be at 9 volts so now we've got an 18 volt charge capacitor in series with 9 volts
10:4510 minutes, 45 secondsthat would give us 27 volts right here and then when this switches back to 18 volts here we'd have to switch this back
10:5310 minutes, 53 secondsdown here to zero volts so that this capacitor could be you know continue to be charged to 18 volts but you know we can do this but you know for it to work
11:0111 minutes, 1 secondwe just need two zero to nine volt clock signals that are opposite of each other so we've got the one from the 505 timer that's switching between 0 and 9 volts
11:0811 minutes, 8 secondswe just need a second one that's switching between 0 and 9 volts that's uh just the opposite and then of course you know once we've got this we could
11:1511 minutes, 15 secondseasily add another diode here going to another capacitor that goes to ground just like we did before and this would
11:2211 minutes, 22 secondsstay at 27 volts and just like we saw in the last iteration this will keep this third capacitor charged to a relatively
11:2911 minutes, 29 secondsconstant 27 volts and of course you can imagine we can keep going with this but let's build this for now we've already got the output of the 505 timer for this
Chapter 8: Building high voltage
11:3811 minutes, 38 secondsfirst clock but we need a second clock that's inverted and for that I'm going to make a pretty simple inverter uh just with a mosfet now mosfets are voltage
11:4511 minutes, 45 secondsswitched so when this gate voltage here goes up to 9 volts the mosfet will switch on and the output here will be
11:5211 minutes, 52 secondsconnected to ground here through the mosfet so that output will go to ground and then when the gate voltage here drops to
12:0112 minutes, 1 secondto zero volts then the mosfet will switch off and this output will be connected through this resistor to 9 volts and so the output here will be the
12:1012 minutes, 10 secondsinverse of the input it's not perfect but it'll work so I have the mosfet here and then connect the output of the 555 timer to
12:1812 minutes, 18 secondsthe gate of the mosfet and the source the mosfet goes to ground and then the drain we've got connected to a 1K
12:2412 minutes, 24 secondsresistor to 5 volts and so here we should have our inverted clock and with our new circuit here what we want is our inverted clock going into
12:3312 minutes, 33 secondsthe second capacitor here so instead of tying this capacitor to ground we'll tie our inverted clock into that second capacitor so that's
12:4112 minutes, 41 secondshere so when our clock is high this will be low when our clock is low this will be high then we'll connect from our second capacitor to our third capacitor through
12:4812 minutes, 48 secondsa diode and here's our third capacitor connected to ground let's give this a try
12:5612 minutes, 56 secondsso we'll connect the battery here and again we've got channel one is hooked up to the 555 timer so that's looking at the output of that channel two I've got hooked up to the output of this little
13:0413 minutes, 4 secondsuh you know simple inverter circuit and so there we see you know what is effectively an inverted copy of the five five timer so we've got our two timer
13:1213 minutes, 12 secondscircuits there for these two inputs now we can kind of just explore what else we've got here so if we go to this first node
13:1913 minutes, 19 secondsright here we're seeing that switching between you know 9 volts and 18 volts like we expect if we go to this next
13:2713 minutes, 27 secondsnote past this diode we're going to see a higher switching voltage this time between you know
13:3413 minutes, 34 secondsnormally 18 volts and 27 volts and then finally on the other side of this diode we should see our final output which is the high voltage and you can see that's
13:4213 minutes, 42 secondsrelatively stable at what is it 5 10 15 20 20 something volts so you know not quite 27 but close enough
Chapter 9: High voltage test
13:5013 minutes, 50 secondsso of course you're probably wondering how far we can take this well we're going to need a bigger breadboard so here I made a charge pump with a ridiculous number of stages because uh
13:5813 minutes, 58 secondswhy not and as you can see it's pretty straightforward you know we just need to invert the clock between each stage yeah but we already inverted the clock here
14:0514 minutes, 5 secondswith this mosfet so to invert it again would just get us back to the original clock so I'm just alternating between those two clock signals for each stage
14:1214 minutes, 12 secondsof the charge pump so let's see what it can do I've got a volt meter hooked up we'll turn that on and we'll hook up a nine volt battery here
14:2214 minutes, 22 secondsand we've got uh 110 volts so I can see the voltmeter is also showing this little lightning bolt symbol which suggests that there's a potentially
14:3114 minutes, 31 secondsdangerous voltage level here and I guess this is the point in the video where the thumbnail promised I'd attempt to electrocute myself so I suppose I have
14:3814 minutes, 38 secondsto attempt to electrocute myself well okay I guess I'll just touch my finger across these two terminals
14:4614 minutes, 46 secondsand I don't feel anything you can see the voltage drops when I touch it because the capacitors are in
14:5314 minutes, 53 secondsfact discharging through my skin but you know these are tiny capacitors so despite the relatively high voltage there's actually very little energy in
15:0215 minutes, 2 secondshere so you know high voltage represents the potential to move a lot of energy but if there just isn't much energy to move I'm not going to feel it do any
15:0915 minutes, 9 secondsreal work so you know sorry this is kind of anticlimactic but I guess that's you know how video thumbnails work
15:1715 minutes, 17 secondsbut anyhow the reason the voltage drops when I touch it is that the capacitors are charging relatively slowly you know because there's just not that much energy moving into them per unit time
15:2615 minutes, 26 secondsand so you know there's discharging through me faster than they can recharge so if you're looking to build yourself a breadboard taser this is not the way to
15:3415 minutes, 34 secondsdo it so what is a charge pump circuit like this useful for well maybe you need to send a signal using a particular voltage level and you
15:4215 minutes, 42 secondsknow with the signal you're not trying to deliver a lot of energy you're just trying to transmit information so for example hypothetically maybe you want to transmit information
15:5115 minutes, 51 secondsusing the standard rs-232 protocol you know in that case ones and zeros are signaled using plus and minus 10 to 15
15:5815 minutes, 58 secondsvolts so if your circuit that's transmitting rs232 happens to only have a 5 volt power supply you know maybe a charge pump like what we built in this
16:0616 minutes, 6 secondsvideo could be a good way to get those other voltages you know if you hypothetically wanted to do that for some reason but anyway hopefully you found that
16:1416 minutes, 14 secondsinteresting and as always thanks to my patrons for helping make these videos possible I'll see you in the next one

Sync to video time
Chapter 1: Interfacing a PS2 keyboard
0:000 secondsin our last video we looked at the signals coming out of a ps2 keyboard interface and saw that it was a pretty straightforward clock and data serial protocol
0:088 secondseach scan code that the keyboard sends is made up of 11 bits and then i built this fairly ridiculous series of shift registers
0:1515 secondsto capture each of those bits so we could see the different scan codes we saw each packet of data had a start bit a stop bit a parity bit and then
0:2222 secondseight data bits that indicated the scan code that the keyboard was sending and i also talked about some ways of interfacing this ps2 keyboard to the 6502 computer project
0:3232 secondsand of course if you want more information about this 6502 computer project you can check out my website eater.net 6502. i've got a whole series of videos
0:4141 secondswalking through building this and how it works and everything and i've also got some kits if you want to build your own at any rate what i want to do is have this so that whenever you press a key on
0:4949 secondsthe keyboard it triggers an interrupt and the cpu will receive that interrupt and be able to read whatever key was pressed or whatever
0:5656 secondsscan code the keyboard sent and so what i've got here is something hooked up that's very similar to what we had at the end of the video i did on interrupts where
1:051 minute, 5 secondsanytime i push this button it will trigger an interrupt through the 6522 interface adapter and just increment a counter and so each
1:121 minute, 12 secondstime i push the button it's incrementing that sometimes you get a couple because the button isn't debounced but anyway we get an interrupt every time this ca1 pin here
1:211 minute, 21 secondsgoes low so we want to hook the keyboard up to this we can connect the keyboard here and then i've got the pins broken out here
Chapter 2: Designing the hardware
1:281 minute, 28 secondsand remember we need power so power as black is 5 volts and brown or excuse me orange is ground so we can hook those up
1:371 minute, 37 secondsto power and ground like that that'll power up the keyboard and then brown is clock and red as data so what we could do
1:441 minute, 44 secondsis get this switch out of here and actually just trigger the interrupt every time there is a clock pulse from the keyboard and then the data pin we
1:521 minute, 52 secondscould you know if we wanted to just hook up to one of these inputs over here or these i o pins that we could use as an input and
2:002 minutesyou know ostensibly this would be enough that we could actually read the keyboard value because we'll get an interrupt on every clock pulse and then we could read the data pin
2:082 minutes, 8 secondsright here and to see what's going on here i could hook up some oscilloscope probes so i've got the ground here for the
2:152 minutes, 15 secondsprobes i'll just hook up over here and then i've got just some wires here that we can hook up
2:222 minutes, 22 secondsthe clock and data like that and then if we press a key on the keyboard
2:312 minutes, 31 secondsit doesn't work and oh that is because that's just really confusing so black is 5 volts ground is orange and i
2:392 minutes, 39 secondsof course got that backwards here so let's hook black to 5 volts orange is there
2:462 minutes, 46 secondsand so we're seeing something and there we go we also see the data on the scope and if i press a key you see the data for that but you also see the counter
2:552 minutes, 55 secondsincrement and the counter should increment every time there's a clock pulse if we reset this if i press a key you'll notice it goes
3:033 minutes, 3 secondsto 11 when i press down on the key and then it goes to 33 when i release the key and that's because when i press the key we get 11 bits to
3:103 minutes, 10 secondsindicate the keys down and then when i release the key we get 11 bits to say that we're getting a scan code for the key that's being released and then we get the scan code for the
3:183 minutes, 18 secondskey that's being released so that's another 11 plus 11 and that gets us to 33 bits so we're getting an interrupt for every clock pulse
3:263 minutes, 26 secondsand like i said we could have the interrupt routine actually read this data bit from the i o port here and just read one bit at a time for every
3:343 minutes, 34 secondsinterrupt and you know from that piece together the entire message from the keyboard we could do that but i don't think that's ideal and the reason for that
3:423 minutes, 42 secondsis if we look at the timing of these clock pulses you can see that if we let's see if we try to measure the the period here
3:503 minutes, 50 secondsum you see it's 85 microseconds in other words we're getting an interrupt every 85 microseconds
3:583 minutes, 58 secondsand you know we've got a one megahertz clock here and so one megahertz is going to be you know one pulse or one clock pulse every
4:054 minutes, 5 secondsmicrosecond so 85 microseconds is 85 clock cycles so we're going to get an interrupt every 85 clock cycles
4:124 minutes, 12 secondsso that doesn't really give us the opportunity to run very many instructions per interrupt i guess another way to look at that is if we use a separate interrupt to read every individual bit
4:214 minutes, 21 secondswe're going to be using a lot of cpu cycles just to read in a byte from the keyboard when you know we saw in the last video that we could
4:284 minutes, 28 secondsbuild a circuit that reads all those bits into a register and has those eight bits ready to be read you know all at once so we can do that we can use the shift
4:364 minutes, 36 secondsregister to read in those eight bits and then present them here on these eight input bits or these eight i o bits for the the versatile interface adapter
4:444 minutes, 44 secondsbut then what we need to do is instead of triggering an interrupt for every bit we need to trigger an interrupt once we've read 11 bits and
Chapter 3: Creating a clean interrupt
4:524 minutes, 52 secondsso we could use some sort of counter circuit to do that where we count the number of pulses and then trigger a pulse after 11 pulses the problem with that
5:005 minutesthough is if we look at what we've got here we got 11 pulses for
5:065 minutes, 6 secondseach key code but if we're just counting them we may have some difficulty identifying you know did we count these 11 pulses and therefore we should look at the last
5:155 minutes, 15 secondseight bits that we received or do we maybe count eight of these pulses and three of these pulses and so if we look at the last eight bits
5:235 minutes, 23 secondsreceived that wouldn't actually correspond with the key code so we need some way of you know detecting the beginning and end here and i think the easiest way to do that
5:315 minutes, 31 secondsis actually just using time because after we get these pulses there's always some amount of delay even here where the keyboard is sending these two scan
5:395 minutes, 39 secondscodes immediately one after the other because this is the signal saying we're releasing the space bar so that that all just happens at once and so there's there's a gap in here and we can try to
5:475 minutes, 47 secondsdetect that and usually when i want to do something with timing like that one of the first things i'll think of is using a resistor capacitor circuit or
5:555 minutes, 55 secondsrc circuit where we can take advantage of the fact that if we have a resistor charging a capacitor it is going to take some time for that capacitor to charge through the resistor
6:046 minutes, 4 secondsor for the capacitor to discharge through a resistor so what i'm doing here is just hooking the clock signal up to an inverter this is uh this chip is a 74
6:126 minutes, 12 secondshc-04 which is just it's got six inverters on it and so i'm just hooking the clock up to that so that we are inverting the clock signal so that we have a high going
6:206 minutes, 20 secondspulse for each clock which we'll need anyway for the shift register so the output of the inverter is here and we can hook up another oscilloscope
6:286 minutes, 28 secondsprobe to take a look at that so get that connected
6:346 minutes, 34 secondsand turn that on and here we go so that's just the same as the clock pulse but it's inverted so let me
6:436 minutes, 43 secondszoom in there so we're looking at a single a single pulse and so now what we can do with the output of this inverter is run it
Chapter 4: Fine-tuning the timing
6:506 minutes, 50 secondsthrough a resistor and then a capacitor to ground so what will happen is when this clock
6:586 minutes, 58 secondspulse goes high all of the current flowing out of that pin will flow through the resistor and essentially into the capacitor to charge the capacitor to ground
7:067 minutes, 6 secondsand so this point here will start out at zero and then it will slowly ramp up as the capacitor charges through the resistor and then when the output here
7:157 minutes, 15 secondsdrops back to zero then this point here won't immediately go to zero it'll stay at five volts
7:227 minutes, 22 secondsand then slowly discharge as the capacitor discharges um you know essentially through the resistor into that pin that's that's now
7:307 minutes, 30 secondsat zero volts so let's put the the oscilloscope probe there and you can see what i'm talking about now if i press a key there we go you can
7:377 minutes, 37 secondssee that instead of immediately going high and on low it's taking some time to charge and discharge charge and discharge and you know we can kind of change the
7:457 minutes, 45 secondsshape of this by adjusting the the size of the resistor and capacitor that we're using to sort of change the rate that that's charging and discharging so this
7:547 minutes, 54 secondsresistor i'm using here is just a 4.7 k resistor which i just kind of grabbed randomly but we can replace it with a little resistor substitution thing here which
8:028 minutes, 2 secondsmakes it very easy for us to experiment with different values and you know of course we could uh you know actually do some math and calculate the the time constant with the resistor and
8:118 minutes, 11 secondscapacitor but for something like this i find it easier just to kind of play around with different values so we had 4.7 k
8:178 minutes, 17 secondsso that's 4.7 and this little resistor substitution thing i'm using it's got a bunch of resistors on the back here
8:258 minutes, 25 secondsand then you just set these jumpers to set whatever value you want and then you get that value here so it's very easy to just swap it's basically the same as swapping
8:328 minutes, 32 secondsin different resistors but it's a little bit easier so this should be the same as what we had and that looks about the same but if we go with a lower value so
8:418 minutes, 41 secondsinstead of 4.7 k let's say we go just 2k you see that the the slope is a little
8:508 minutes, 50 secondsbit steeper right because we're we have a smaller resistor so the capacitor is charging faster we can go even smaller
8:598 minutes, 59 secondsand it's even steeper but if we go bigger so let's do 20k that's a lot bigger and here
9:069 minutes, 6 secondslook at this let me zoom out a little bit you see we just get this kind of big lump here as the clock pulses are
9:159 minutes, 15 secondsstarting to blur together because you see it starts to charge slowly and then it discharges then the next clock pulse
9:239 minutes, 23 secondsit charges and discharges a little bit and so it kind of slowly works its way up and then eventually once the clock pulses stop you can see
9:319 minutes, 31 secondsit slowly starts to discharge and so we can play with different values so maybe let's try 10k see what that looks like
9:409 minutes, 40 secondsso 10k you know it's a little spikier um because again it's charging and discharging faster but still it's not getting back down to zero between any of these pulses
9:489 minutes, 48 secondsbut i think ideally what i'm going for here would be something that you know at the beginning of the clock
9:569 minutes, 56 secondspulses if we can get the signal to kind of go high and then stay like relatively high until we get the end and then go down then we can use that
10:0410 minutes, 4 secondsfalling edge here at the end to say like hey we've just gotten the 11 bits and trigger the interrupt on that so i want to sort of dial this in so
10:1210 minutes, 12 secondsthat it it kind of captures the entire event as a single pulse and there's a couple tricks that i can use to do that so one would be you can
10:2010 minutes, 20 secondssee we've got this slope as the capacitor charges as well as a slope as it discharges and that's because it's charging through
10:2810 minutes, 28 secondsthe resistor and it's also discharging through the resistor well if we want we can have it only discharge through the resistor by putting a diode across where this
Chapter 5: Refining with a diode
10:3610 minutes, 36 secondsresistor is so this is just a little signaling diode like a 1n914 or something like that and so what would happen here is you
10:4410 minutes, 44 secondsknow normally the the capacitor would discharge through the resistor here but if we've got this diode here then the capacitor can discharge
10:5210 minutes, 52 secondsthrough the diode and the diode's not going to offer any resistance so the capacitor will essentially discharge immediately but then when it goes to
11:0111 minutes, 1 secondcharge you know the diode only lets a current flow one way so when it charges it's going to have to charge through the resistor and so that's going to take
11:0811 minutes, 8 secondsmore time so if we look at what happens here we'll see it's charging slowly but then when it goes to discharge it discharges
11:1711 minutes, 17 secondsimmediately so we can kind of alter the shape of this in in this way as well but i think actually in this case what we want is we want it to charge quickly
11:2511 minutes, 25 secondsand then discharge slowly so it stays high you know as much as possible here so let's try flipping the diode around so that way it will
11:3311 minutes, 33 secondscharge through the diode quickly and then discharge through the resistor slowly now if we see what this looks like
11:4111 minutes, 41 secondsthat's a little more interesting because it goes high immediately and then it discharges slowly so it tends to stay high as long as the clock pulses are happening
11:4911 minutes, 49 secondsand then it eventually you know sort of discharges and goes low after these clock pulses are done so it stays like i guess
11:5611 minutes, 56 secondsrelatively high and if we wanted to stay sort of more high i guess what we could do is we could use a bigger resistor so that it doesn't discharge as quickly
12:0312 minutes, 3 secondsso instead of you know we got 10k here let's try 30k and if we see what that looks like you
12:1112 minutes, 11 secondscan see there it's discharging a little bit slower so it tends to stay sort of more high until it gets to the end here and then
12:1912 minutes, 19 secondsit discharges more slowly so there's a little bit of a trade-off here but you can see we're now starting to get um this to where we have something looks
12:2712 minutes, 27 secondslike kind of a more defined pulse for each scan code so that actually looks pretty good so maybe i'll
12:3412 minutes, 34 secondsreplace this now with a real resistor and this was 30k i've got a 33k resistor so that seems
12:4212 minutes, 42 secondsclose enough so we'll put that in and we just verify that that's working the same yep that looks good so now the question
12:5112 minutes, 51 secondsis how do we sort of square this off right because this this isn't really a digital signal anymore we want this to be a nice clean square wave that we can feed into the
12:5912 minutes, 59 secondsinterrupt request pin well let's see what happens if we just feed this signal back into one of the other inverters on this chip so we could feed it into just this next
13:0713 minutes, 7 secondsinverter here and then look at the output of that inverter and so what what should happen here i would think
13:1513 minutes, 15 secondswould be that you know as the signal gets to sort of into the you know closer to five volt sort of high territory then this inverter should sense that as
13:2313 minutes, 23 secondsa high signal and send the output you know low and it should be a definite low because this is a digital uh inverter and at the end of the pulse
13:3113 minutes, 31 secondswhen uh when this starts to tail back off down to zero at some point it'll cross some threshold and it'll detect this input as low again and then the output
13:4013 minutes, 40 secondsshould go high and so hopefully by running it through the inverter again like this that should convert this like sort of analog-ish signal back into a nice digital signal so let's
13:4813 minutes, 48 secondssee what we've got well there we go and now we've got a nice digital rising edge here right after we've received all the bits
13:5513 minutes, 55 secondsfor each scan code that we can use for our interrupt and if we zoom out here and what we should see is we should see three pulses for each
14:0414 minutes, 4 secondskey press one when the key is pressed down and then two for when the key is released so that should be perfect for our interrupt handler so let me go ahead and
14:1214 minutes, 12 secondstidy this circuit up a little bit now that we think we've got something that that's working and so i'm not changing anything here
Chapter 6: Addressing signal noise
14:1914 minutes, 19 secondsthis is the same 33k resistor and this is the same 0.01 microfarad capacitor
14:2614 minutes, 26 secondsgoing to ground there and then the same diode going across the resistor there and those are all going into the input of another inverter and the output of
14:3414 minutes, 34 secondsthat inverter is that signal that triggers for each scan code and so i'm going to connect that to the interrupt input over here and so
14:4214 minutes, 42 secondsnow if we reset this if we press a key we should see it count three interrupts one for the key down and two for the key up
14:4814 minutes, 48 secondsso let's go ahead and do that and that's not quite what we got so for some reason we're getting nine let me try that again
14:5714 minutes, 57 secondsyeah for some reason we're getting extra counts here we're not we're not exactly counting what we think we should be counting and certainly if we look at the oscilloscope we're still seeing the
15:0515 minutes, 5 secondspulses that we we think we should see but it seems like for some reason we're counting extra pulses so let's take a closer look here
15:1415 minutes, 14 secondsso let's set up our trigger for channel three and then we'll do uh yeah i guess well
15:2015 minutes, 20 secondslet's see rising edge and then
15:2715 minutes, 27 secondszoom this in and look at that for some reason
15:3515 minutes, 35 secondsthat rising edge is really noisy and i think what's happening is in all that noise we're counting extra
15:4215 minutes, 42 secondscounts in other words the interface adapter is seeing some extra i guess what it thinks are rising edges there and counting those as extra interrupts
15:5015 minutes, 50 secondsso what's going on with that well let's look back at the original sort of analog signal that we're feeding in there i'll put the green
15:5715 minutes, 57 secondstrace on that now let's take a look at that and if we zoom out a bit here we can see what's going on here
16:0616 minutes, 6 secondsand what i think is happening is as this green signal is discharging through the capacitor we're passing through this area here where it really isn't either high or low
16:1516 minutes, 15 secondsand it's it's kind of right at this area here where we're getting that i think ambiguous signal and actually if we look at the data sheet for the 74
16:2316 minutes, 23 secondshc-04 which is that inverter we're using we're feeding that decaying signal into one of these inverters and we're taking the output of it
16:3116 minutes, 31 secondsand we're getting that noise on that output and then we're feeding that noise in as the as the interrupt to our cpu and we're detecting extra rising edges there
16:4016 minutes, 40 secondsand so i think what's happening is if we look at the the specs for the input of this it's got a it specifies a minimum high level voltage and a maximum low level
16:4816 minutes, 48 secondsvoltage so it says anything above and it's got i guess typical here the minimum input voltage for a high is 3.15 volts and
16:5816 minutes, 58 secondsthen the maximum input for a low is 1.35 volts so it says if it's if it's above 3.15 volts it's going to be high
17:0517 minutes, 5 secondsif it's below 1.35 volts then it's going to be low so up here no problem this is high and so the inverter says it's high and
17:1317 minutes, 13 secondsinverts it and it comes out low down here no problem it's low it's below that threshold and so the inverter says that's low inverts it and the output is high
17:2117 minutes, 21 secondsbut in this little middle range here um it's kind of anyone's guess what it's going to do and the datasheet doesn't really tell us it just gives us
17:2917 minutes, 29 secondsa minimum high and a maximum low as for anything in between no guarantees and so i think that's our problem
Chapter 7: Using a Schmitt trigger
17:3717 minutes, 37 secondsfortunately there's a different chip we can use so this is the 74 hc-04 hex inverter and there's a 74 hc-14 which is a hex
17:4617 minutes, 46 secondsinverter as well and it's got a schmitt trigger and so you know the pin out looks pretty similar right it's it looks to be you know six inverters you know arranged
17:5417 minutes, 54 secondsthe same way but if we look at the specs for it you'll see that it gives a positive going threshold and a negative going
18:0218 minutes, 2 secondsthreshold and that's different than what we saw before where we just had a minimum high and a maximum low because what this is saying is that if
18:1018 minutes, 10 secondswe have a voltage that goes from let's say 0 to 5 volts the maximum low level is 1.35 so any time we're
18:1818 minutes, 18 secondsbelow 1.35 that's low over here and then it says the minimum high is 4.5 so any or not 4.5 3.15
18:2618 minutes, 26 secondsso anytime we're above 3.15 over here that's a high but it doesn't say anything about what happens in the middle there
18:3318 minutes, 33 secondsand that's where we're running into problems is is our voltage is passing through and spending a bunch of time in this region here and it's not really sure well
18:4118 minutes, 41 secondsyou know i is it is it low or is it high and so we're getting it sort of switching rapidly and we're getting that noise
18:5018 minutes, 50 secondswhat the 74 hc one four does is it gives us a positive going threshold and a negative going threshold so as our voltage goes from 0 to 5 volts
18:5918 minutes, 59 secondslet's say we have this positive going threshold that says see as a minimum and a maximum typical
19:0819 minutes, 8 secondsis 2.7 minimum and okay 2.7 maximum so this is saying as our voltage goes from 0 to 5
19:1419 minutes, 14 secondswhen it hits 2.7 volts that's the threshold for saying it's now a high signal and that's a positive going threshold
19:2319 minutes, 23 secondsbecause that says when the voltage is going in that direction but then it also gives a negative going threshold voltage and that's going to be
19:3019 minutes, 30 secondsa minimum of 1.8 and a maximum of 1.8 so 1.8 volts typical i mean it's got other guaranteed limits and so forth
19:3819 minutes, 38 secondsbut typical is going to be 1.8 volts is the negative going threshold and so what that's saying is if we're already you know up here at 5 volts and our voltage is decreasing
19:4619 minutes, 46 secondsit's going to consider it to still be high until it hits that 1.8 volts and once it hits 1.8 then it's going to go and say oh now that's a low
19:5419 minutes, 54 secondsso if we're going in that direction we have a negative going threshold of 1.8 and so now it's no longer ambiguous what happens in this region in between so if
20:0220 minutes, 2 secondsour voltage is below 1.8 then no question it's low if it's above 2.7 then no question it's high but then in this region in the middle well it
20:1120 minutes, 11 secondssort of depends on where we were before so if we were high then it's going to stay high until it gets below 1.3 and then it goes low
20:1820 minutes, 18 secondsor if it started out low and we're in this region then it's going to stay low until we go above 2.7 so that should get rid of the noise
20:2620 minutes, 26 secondsand so this sort of mechanism here is referred to as a schmitt trigger and if you look again back at the the symbol for it
20:3420 minutes, 34 secondsit looks just like a regular inverter but it has this little symbol in the middle that looks a lot like what i drew although actually this one appears to be backwards from what i drew
20:4220 minutes, 42 secondsuh maybe they're trying to indicate that it's an inverter but uh but anyway that little symbol there suggests that this is a schmitt trigger which which has those
20:5020 minutes, 50 secondsthose separate thresholds for going high versus going low but otherwise you can see the pin out is the same and that's very convenient because it means we can just take our 74
20:5820 minutes, 58 secondshc-04 pop it out put in a 74 hc-14 schmidt trigger and it should work the same except
21:0621 minutes, 6 secondshopefully not be quite so noisy so let's reset this and now let's press the key on the keyboard again and there we go we get three pulses just
21:1421 minutes, 14 secondslike we expected and if we look back at our oscilloscope we see a nice clean pulse there so just as this decays bam there's our there's our
21:2321 minutes, 23 secondstransition that's perfect that's just what we want and if we press and hold a key we can see it gets the automatic repeat and then when we release it we get the
21:3221 minutes, 32 secondstwo scan codes telling us that we released it yeah each key gives us three scan codes
21:3921 minutes, 39 secondsso i think this will work really well and so now what we need to do is when we get that interrupt that says that we got a key press or a scan code from the keyboard we need
Chapter 8: Implementing the shift register
21:4721 minutes, 47 secondsto just read in the value that the keyboard sent because the nice thing about this setup here if we go back and look at the
21:5421 minutes, 54 secondsdata pin here we're reading all of the bits from the keyboard and then we get this rising
22:0322 minutes, 3 secondsedge right afterwards so if we feed all of this into a shift register and then use this rising edge to trigger an interrupt the interrupt handler can read the eight
22:1022 minutes, 10 secondsbits out of the shift register and we'll have our scan code so i'm going to tidy this up a little bit more i'll get the oscilloscope probes out of here
22:1922 minutes, 19 secondsand then replace this jumper and it's always a good practice to tie any unused inputs of gates either high or low rather than leave them floating
22:2722 minutes, 27 secondsand then i'll feed the data signal from the keyboard into a shift register just like i did in the last video
22:3322 minutes, 33 secondsso these are 74 hc 595 shift registers get this stuff out of here and i'll
22:4122 minutes, 41 secondsconnect power and ground to those and then those need a clock input from the keyboard and remember from the last video we do need to invert that and we're running it
22:4922 minutes, 49 secondsthrough this inverter here but we don't want to use the output of that because that's got that capacitor to ground so let's actually use another inverter so let's take that signal
22:5722 minutes, 57 secondsrun it into this third inverter over here and then take the output of that and run that into the clock input
23:0323 minutes, 3 secondsof the 74 ht595 and then that same clock of course will feed both of them and so that's the shift clock that's going to clock each
23:1123 minutes, 11 secondstime we get a new bit um the 75 for hc 595's also have a latch clock that in the last video i was just using i was feeding it into another inverter
23:1923 minutes, 19 secondsand using the gate delay of that to to trigger the latch clock so that the latch clock would would also clock on every bit in this case we don't really need to do
23:2623 minutes, 26 secondsthat because we don't really care that the data is output to the latch until all of the data is there and we already have this convenient signal
23:3423 minutes, 34 secondsthat's going to give us a nice rising edge once all of data has arrived so we can use this same signal that we're using for our interrupt
23:4123 minutes, 41 secondsto feed the the latch clock since that signal tells us when all the data is ready and we want to latch the data when it's ready
23:4823 minutes, 48 secondsso that'll work perfectly now we've got the reset pins that need to be tied high and the output enable pins that need to
23:5623 minutes, 56 secondsbe tied low and then the data input goes to pin 14 here and then we can cascade the output of
24:0324 minutes, 3 secondsone into pin 14 of the next one and so that should be pretty much everything to get each scan code clocked in and broken out onto the
24:1024 minutes, 10 secondsoutputs of the 74 hd595s and so now we just need to connect those to the i o pins of the of the versatile interface
24:1824 minutes, 18 secondsadapter so that the cpu can read them at the appropriate time and of course we're getting 11 bits uh clocked through here
24:2524 minutes, 25 secondsum but i'm only going to hook up eight of them the actual eight data bits so i'm not going to hook up the start bit to stop it or the crc bit so you know if i had more inputs here i
24:3424 minutes, 34 secondscould do that and we could check those as sort of a sanity check but for now i'm not going to worry about that we'll just assume that if we receive a
24:4224 minutes, 42 secondskey code then it's valid and so just to verify if we reset everything when we press a key yep we're counting
24:5124 minutes, 51 secondsscan codes now but in theory when we get that interrupt we should be able to just read the scan code instead of just counting it so let's modify our code to do that so
Chapter 9: Reading keyboard data
25:0025 minutesif we look at the interrupt handler we've got right now we are incrementing the counter and then if the counter rolls over then we increment the high
25:0825 minutes, 8 secondsbyte of the counter and then in any case we do a bit test from port a which just causes a read from port a which is uh what is needed to get the versatile
25:1525 minutes, 15 secondsinterface adapter to reset the interrupt line and then we return from the interrupt so we're just incrementing the counter anytime we get an interrupt
25:2325 minutes, 23 secondsso what we could do here is instead of just doing a bit test of port a we could do a read of port a and port a of course is where we just hooked the shift register
25:3025 minutes, 30 secondsup to so this will read the key code that's coming in and then instead of incrementing the counter we can just put whatever we've read from
25:3825 minutes, 38 secondsport a into the counter address and then since the rest of our program is just always continually printing the counter onto the screen then whatever we read from the keyboard
25:4625 minutes, 46 secondswill be printed on the screen and then i think the other thing we might need to change is the pcr this peripheral control register
25:5425 minutes, 54 secondswhich is a register in the versatile interface adapter this uh last bit here sets whether we're looking for a rising edge or a falling edge
26:0226 minutes, 2 secondsbecause the way we've got that interrupt request line set up is it goes low once we start getting the clock signals and then after all the clock signals for a particular key code have
26:1126 minutes, 11 secondscome through then it goes high so when it goes high that's when we have a complete scan code and that's when we want our interrupt so we want to look at that on the rising
26:1826 minutes, 18 secondsedge so let's save this assemble it
26:2626 minutes, 26 secondsand write it to the eeprom so let's put this back in and reset everything and so the counter
26:3426 minutes, 34 secondsis 0 because that's what we initialize it to but if we press a key it looks like we're getting some
26:4326 minutes, 43 secondsdifferent values and what i'm seeing is for space bar we're getting looks like 41 and that checks out because the key the
26:5126 minutes, 51 secondsscan code for space bar is is 2 9 hex and and 2 9 hex to decimal is 41 in decimal so we're getting 41
26:5926 minutes, 59 secondsbecause we're converting this to decimal here and then i think the zero is because when we release the key we get that f0 release code and f0 if we
27:0827 minutes, 8 secondsconvert that to decimal is 240. so i think it's printing 240 and then it's printing 41 on top of it it's not clearing the screen between each
27:1527 minutes, 15 secondseach update and then it's just it's just happening so fast we don't see that but if i press the different keys we do see the codes for the different keys
27:2327 minutes, 23 secondsand so if i press a for example we get 28 and the scan code for a is 1c in in hex and so that is 28 decimal
27:3027 minutes, 30 secondsso it looks like we're you know reading keys from the keyboard so at this point we're basically done with the hardware part of this keyboard interface although we could certainly make the
27:3827 minutes, 38 secondssoftware much better and so that's what i'm going to do in the next video is update the interrupt handler software to interpret those scan codes and be
27:4527 minutes, 45 secondsable to figure out if we're pressing a key or releasing a key convert the scan code to an ascii character and then put those characters into a
27:5327 minutes, 53 secondskeyboard buffer so that if there's other software running it can just read from that keyboard buffer to see which keys were pressed and we could use that to read those keys
28:0028 minutesinto memory or print whatever we're typing on the screen or whatever else we wanted to do and so i'll dive into that software in my next video and there's actually
28:0828 minutes, 8 secondsalready a draft of that video over on patreon where i've been getting some really good feedback from my patrons so of course as always i want to say thanks to
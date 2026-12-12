Chapter 1: Why build on breadboards?
0:000 secondsis it a good idea to build an entire computer from scratch on bread boards like this well it might seem like a strange question for someone who's basically made an entire youtube channel
0:088 secondsout of doing precisely that and I sell kits with all the parts so you can do it yourself so obviously I'm a pretty big fan of building computers on bread boards and
0:1515 secondsthe big reason I really like it is that it forces you to think through how everything works you know what I felt like something was missing with these projects where you get a premade circuit board and you just solder a bunch of
0:2424 secondscomponents to it and don't get me wrong it's great if you want to learn how to solder but once you know that I I just don't see how attaching a bunch of components to a circuit board teaches you much about
0:3232 secondselectronics in fact the typical experience is that you solder the whole thing together plug it in and it it just works the first time there's nothing to
0:4040 secondstroubleshoot there's no need to understand how it works and so you don't this on the other hand you know it really forces you to think about each individual connection to each pin and as
0:4949 secondsyou build each section testing it you know each as you go there's a very good chance things aren't going to work perfectly the first time and that's a good thing
0:5757 secondsyou know forces you to think about why and it helps you build a deeper intuition for how it all works and so that's what I really like about doing big projects like this on bread boards
Chapter 2: Breadboard quality issues
1:061 minute, 6 secondsbut aside from being a lot more work which which i think is a good thing there are definitely some caveats to be aware of when building complex projects
1:131 minute, 13 secondslike this on bread boards first not all bread boards are the same there's a big difference in quality between the cheap $2.00 bread boards you can get and a higher quality you know eight or nine
1:211 minute, 21 secondsdollar bread board and it's true they look pretty similar but let's take a look inside each row on their bread board is connected with a metal strip that grabs the wires that are inserted
1:301 minute, 30 secondsand if I dig under the backing here I can remove that metal piece so we can take a closer look at it and here it is
1:381 minute, 38 secondsis what it looks like if we take a closer look you can see the wires are inserted like this here and make contact
1:451 minute, 45 secondswith with the metal here and in a good quality breadboard these this metal is nice and flexible and you can see even if you insert the wire it kind of a
1:531 minute, 53 secondsweird angle like this it it flexes like that and then pops back nicely you can
2:012 minutes, 1 secondalso see it's nicely shaped so that when you insert the wire from the top which is which is what you'd be doing you know it kind of finds its way in there nicely
2:092 minutes, 9 secondsso these make very good contact with the wire bring back so they last a long time and everything else now let's take a look at
2:162 minutes, 16 secondsthe cheaper breadboards a construction on the cheaper breadboard is pretty much the same so it's actually pretty hard to tell the quality just by looking at a
2:232 minutes, 23 secondsbreadboard which is unfortunate because it means it's easy to pay for a high-quality breadboard and end up receiving one that's lower quality and I may not even be the fault of the person
2:322 minutes, 32 secondsselling it to you since they may just not realize that there's such a big difference but anyway here's the same piece from the cheap breadboard so let's
2:392 minutes, 39 secondstake a look at the difference and so you can see it's the same basic shape but right away you can see there's a huge difference here you know the metal is
2:462 minutes, 46 secondsjust not not as springy and so it doesn't snap back together and so it may not make great contact with the wire as
2:542 minutes, 54 secondsyou can see here and it actually gets worse you know over time if you you know insert something big you can actually
3:023 minutes, 2 secondsbend this out of shape and I mean that's maybe a little bit extreme for what you might stick into a breadboard but once that's bent out of shape you know
3:093 minutes, 9 secondsnothing you know you're not going to make great contact there and so the quality of this breadboard and the quality of the connections you're going
3:163 minutes, 16 secondsto get is is much worse so there's a big quality difference and you can even see the you know just the shape of the of the the top there where the wire goes in
3:253 minutes, 25 secondsis very different and and much less consistent on the lower quality one so the quality of the breadboard matters you can run into a lot of problems
3:333 minutes, 33 secondsbuilding a more complex project like a computer on these cheaper bread boards because he just can't be assured that all the wires are making good contact and you can check out my website for
3:413 minutes, 41 secondsmore information on what bread boards I recommend and of course if you get any of my kids they're all gonna come with these high quality bread boards but okay even with the best bread boards there's
Chapter 3: Capacitance and stability
3:503 minutes, 50 secondsstill a lot of limitations to building a complex design like a computer on bread boards versus a custom printed circuit board or even these you know soldered
3:573 minutes, 57 secondsprototyping boards and that's because the physical properties of the conductors in a circuit whether that's the traces on a printed circuit board or
4:044 minutes, 4 secondsthe wires and and bread boards in in something like this you know those conductors and everything have physical
4:114 minutes, 11 secondsproperties that affect the circuit for example it's easy to look at two wires like this you know let's say these two wires here and think well okay you know
4:184 minutes, 18 secondsthis wire connects this point here to this point here this wire connects this point here to this point up here and maybe they don't really have anything to do with each other
4:264 minutes, 26 secondsand that's not entirely true you know anytime you have two pieces of metal close together like you have these two wires that are close together maybe you actually have a capacitor and that's why
4:344 minutes, 34 secondsthe schematic symbol for a capacitor is two plates next to each other but not touching and the way a capacitor works is you have a difference in electrical
4:414 minutes, 41 secondspotential on either side and a charge builds up between these two plates and another way of saying that you have a difference in electrical potential
4:494 minutes, 49 secondsbetween two points is saying that you have a voltage across those points that's you know that's what a voltage is it's always you know sort of a voltage
4:564 minutes, 56 secondsmeasured between two points and it's just the difference in electrical potential between those points but with a capacitor in here if you try to change
5:045 minutes, 4 secondsthat voltage the capacitor will will actually try to prevent that you know so if you try to increase the voltage by by you know adding more charge to one side
5:125 minutes, 12 secondsthe capacitor is actually going to absorb that charge and charge up a bit before the the voltage between these points actually changes and then if you try to decrease the voltage here by by
5:215 minutes, 21 secondspulling some of that charge away the capacitor will discharge as much as it can to keep the voltage from dropping and you know sometimes you want that so
5:295 minutes, 29 secondsfor example on the power rails you actually don't want the voltage to fluctuate right we have five volts coming in and you know we want five volts everywhere on our power rails to
5:375 minutes, 37 secondsbe actually 5 volts we don't want it dropping and things like that so if if a chip is switching circuit on and off and it has to draw more current to do that
5:455 minutes, 45 secondswe don't want the voltage on that power rail to drop and so it's actually a good practice to add some capacitors just across the power rail like this so
5:535 minutes, 53 secondsactually add a couple of point 1 micro farad capacitors here across the power rails to help stabilize the 5 volts that are on those power rails and really the
6:016 minutes, 1 secondthe best practice here is to have one of these capacitors for every chip that's on on in your circuit so for example we could have a capacitor here directly
6:086 minutes, 8 secondsfrom 5 volts to ground across this power rail for for this chip here like this so that means that if this chip has has any
6:166 minutes, 16 secondschange in the amount of current it needs to draw from them from its power rails it's always going to see a consistent 5 volts or as close as close as we can get
6:246 minutes, 24 secondsto that and so the closer you can put the capacitor to the power inputs for any particular chip the the more the
6:326 minutes, 32 secondsbetter stabilized the power is going to be for for that chip and that's I guess one of the other maybe drawbacks of breadboards is that it's it's you know
6:396 minutes, 39 secondskind of hard or at least inconvenient to get these capacitors directly across the power rails of a chip like this you've got to kind of put it across and some of
6:486 minutes, 48 secondsthese chips they're the powers are just gonna be an inconvenient place but I think you know for what we're doing it's probably good enough just to have a
6:556 minutes, 55 secondscouple capacitors here these will still help stabilize the power rails without you know really getting in the way too much so that's fine you know we can add
7:037 minutes, 3 secondscapacitors here if we want to stabilize the voltage and keep the voltage from changing like we do on our power rails but elsewhere you know we have signals that need to change voltage rapidly you
7:117 minutes, 11 secondsknow any of these signals need needs to change voltage rapidly because they're you know carrying signals and and and and that has to change and so the stray capacitance that
7:207 minutes, 20 secondsinherently exists in the breadboard or even a printed circuit board can cause problems and you know since one factor that determines how much charge a
7:277 minutes, 27 secondscapacitor can hold is the is actually the physical area of the conductive plates in that capacitor you're more likely to have a lot more capacitance in
7:357 minutes, 35 secondsa breadboard circuit just because you've got a lot more metal in here you know in the breadboard and in all these wires then you might have in other types of circuits now another related phenomenon
Chapter 4: High-frequency effects
7:447 minutes, 44 secondsis inductance and if you've learned a little bit of physics you might know that anytime you have a current flowing through a wire like this there's a
7:517 minutes, 51 secondsmagnetic field that is generated around that wire of course if you have a lot of wire especially wound up like this you can use that magnetic field to do work
8:008 minutesand that's how a motor works and that actually works in Reverse as well so right now I'm using current to generate
8:088 minutes, 8 secondsa magnetic field that's pushing against this fix magnet here but any motor is also a generator and that's because a changing magnetic field
8:168 minutes, 16 secondsaround the wire will induce a voltage in the wire so when I spin this the magnetic field from the permanent magnet changes relative to the wire and induces
8:258 minutes, 25 secondsa voltage in the wire so what does this mean for a breadboard computer well you know if you've got a wire with a current going through it you're gonna have a magnetic field around that
8:338 minutes, 33 secondswire and if the current flowing through the wire changes then the magnetic field is going to change so if we go from a
8:418 minutes, 41 secondssmaller current to a larger current we're gonna go from a smaller magnetic field to a larger magnetic field but remember if you have a changing magnetic
8:488 minutes, 48 secondsfield around the wire then the voltage that'll induce a voltage in the wire and it just so happens that the voltage
8:558 minutes, 55 secondsthat's induced will oppose the change in current and say you've got capacitance which opposes a change in voltage and
9:029 minutes, 2 secondsinductance which opposes a change in current and both effects are relatively small unless that voltage or current is changing very rapidly
9:109 minutes, 10 secondswell how rapidly you know if we take the 6502 computer that we're building I've said that I plan to run this at one megahertz so are we gonna have any
9:189 minutes, 18 secondsissues with one megahertz signals you know so that's potentially alternating between zero and five volts a million times per second you know that can be a problem well we can run a little
9:279 minutes, 27 secondsexperiment I've got a breadboard here with a bunch of connections and I can feed a signal in on one side and you can see I'm measuring that signal as well and we look on the oscilloscope you can
9:359 minutes, 35 secondssee there's this 100 kilohertz sine wave that we're measuring going in and so that goes in on this side and then it goes through a whole bunch of connections and then we can measure it
9:449 minutes, 44 secondscoming out over here now I also have a resistor here to kind of isolate the input and output measurements and aside from that induced current that we're
9:539 minutes, 53 secondsgoing to be looking at that I mentioned I don't expect any current flowing through that resistor so Ohm's law says no current flowing through it means no
10:0010 minuteschange in voltage so we should measure the same voltage going in here and coming out over here so here's the signal going in it's a 1 kilohertz sine wave and we're measuring that over on
10:0910 minutes, 9 secondsthe left here but we'd also measure the output on the right and so if I overlay that you can see it's pretty much the
10:1610 minutes, 16 secondssame thing and you know that's not too much of a surprise since we basically just have a wire going through the breadboard but if we increase the frequency and can dial this up so that
10:2410 minutes, 24 secondswas 100 kilohertz so if we keep going up when got to one night one megahertz zoom in here and it
10:3210 minutes, 32 secondsstill looks like pretty much the same signal going in and out but if we keep going higher and higher frequencies zoom in here you actually start to see
10:4110 minutes, 41 secondssomething happening here you see the output which is the yellow actually now the yellow is the input so you see so you see the green which is the output is actually shifting a little bit from the
10:4910 minutes, 49 secondsyellow so there's there's a phase shift happening there which is kind of interesting and that is perhaps because that inductance and capacitance that I
10:5710 minutes, 57 secondstalked about is going to resist a change in voltage it's going to resist a change in current and so it may delay and actually cause that phase shift so we're
11:0511 minutes, 5 secondsstarting to see that and if we go higher and higher frequencies you'll see not only does the phase shift increase but
11:1311 minutes, 13 secondsyou also see the green which is the output is actually decreasing so it's starting to attenuate and so if we go
11:2011 minutes, 20 secondshigher and higher frequencies and that's about as high as we can go up to 20 megahertz as this is as high as I can go with this but you can start to see that
11:2711 minutes, 27 secondsthe green signal which is our output is being attenuated it's being phase shifted and it's being attenuated and actually what I can do is I can automatically sweep through all of the
11:3611 minutes, 36 secondsfrequencies here so to do a let's see frequency response analysis and run
11:4311 minutes, 43 secondsanalysis and what this will do is I'll actually sweep through all the frequencies from a hundred Hertz all the way up to 20 megahertz which is as fast as this will go and what you're seeing
11:5211 minutes, 52 secondsis it's plotting the phase shift which is I believe the red line so you can see that's staying pretty close to zero and then it's also plotting the gain or in
12:0012 minutesour case attenuation which is the blue line and that's also staying pretty close to zero and here we are at 100 kilohertz and still pretty close to zero
12:0812 minutes, 8 secondsas we approach 1 megahertz you see the phase shift is starting to change and that's you know what we saw when we were looking at it ourselves
12:1412 minutes, 14 secondsand then as we get you know looks kind of 5 megahertz or Beyond we're starting
12:2212 minutes, 22 secondsto see the blue line is also dipping by you know a few decibels and so that's showing that at higher and higher frequencies we're starting to lose some
12:3012 minutes, 30 secondsof our signal integrity something else is kind of interesting if we go back and just look at the waveforms here remember that the attenuation and phase shift
Chapter 5: Square waves and harmonics
12:3812 minutes, 38 secondsthat we're seeing is result of both capacitance between conductors here as well as inductance which is actually a magnetic field
12:4612 minutes, 46 secondsthat's generated around these conductors so if we actually change sort of the physical shape here or properties or you know sort of relationships between the
12:5412 minutes, 54 secondsdifferent wires you can see just as I poke at this the the phase shift and the the attenuation that we're seeing is is
13:0213 minutes, 2 secondschanging a bit as well and you know this is at 20 megahertz but I think that's pretty interesting to see that so you
13:1013 minutes, 10 secondscan see at higher frequencies we are starting to see some signal integrity issues but you know we want to run our computer at 1 megahertz here and 1
13:1913 minutes, 19 secondsmegahertz looks like you know no problem right we're you know still zero attenuation our phase shift here hasn't shifted by very much at all 1 megahertz
13:2813 minutes, 28 secondsand even the attenuation that we do see is exaggerated quite a bit because of that resistor I added to make this more of a worst-case demonstration so even in
13:3613 minutes, 36 secondsthis you know pretty messy scenario that we've got here things look pretty clean up to 1 megahertz so we ought to be fine right well it's not so simple that a
13:4413 minutes, 44 secondsclock for the computer is 1 megahertz but it's not a sine wave like we've been looking at it's a square wave you know just toggles from 0 to 5 volts
13:5113 minutes, 51 secondsbut in reality any signal including a square wave is actually made up of sine waves so here's a 1 megahertz sine wave and I'm generating with this first
13:5913 minutes, 59 secondsformula here which has a frequency of 1 million and so you can see the period here is 1 times 10 to the minus sixth or one microsecond so that's 1 megahertz
14:0914 minutes, 9 secondsbut of course it's a sine wave and we're looking for a square wave well we can get closer to a square wave by adding another sine wave to it so here is a 3
14:1714 minutes, 17 secondsmegahertz sine wave and I've made it one-third of the amplitude and if I add these two together so f of X and G of X if I add those together we get this
14:2514 minutes, 25 secondswhich is a little bit more square shaped but if I add to that H of X which is a 5 megahertz square wave at 150 amplitude
14:3214 minutes, 32 secondsso if we add H of X you can see it gets a little more square shaped and we can keep going I can add this next sine wave
14:3914 minutes, 39 secondswhich is 7 megahertz and you can see it gets even more square shaped you know the slopes are a little bit steeper here the tops are a little bit flatter and in
14:4814 minutes, 48 secondsfact to get a true square wave we could add up all of the odd-numbered multiples of the fun mental frequency which in this case is one megahertz and if we add all of those
14:5614 minutes, 56 secondsup all the way to infinity and that would give us a true square wave so let's take a look at this other set up here that I've got it actually got a
Chapter 6: Clock timing requirements
15:0315 minutes, 3 secondsformula here that represents the sum of odd-numbered multiples of a 1 megahertz sine wave and I've got this 2k minus 1
15:1115 minutes, 11 secondsfactor in here as well as dividing by 2 K minus 1 so if K goes you know 1 2 3 4 5 then 2k minus 1 is going to go 1 3 5 7
15:2115 minutes, 21 seconds9 so that gets all of the odd multiples and then we're summing up all of those for K going from 1 all the way up to N
15:2915 minutes, 29 secondswhich right now n is also 1 so right now we're only getting the first term which is why we just see that 1 megahertz sine wave then I've got some other stuff in
15:3815 minutes, 38 secondshere just to kind of scale this up and we're adding 2 and a half here just so that this this wave overall goes from
15:4515 minutes, 45 secondsyou know around zero at the bottom to sort of around 5 at the top just to kind of give us something like that 0 to 5 volt square wave that we're looking for
15:5215 minutes, 52 secondsbut now this makes it easy for us to add more terms because I can just change that N and so this is where we were
16:0116 minutes, 1 secondbefore with n equal to 4 with 4 terms but we can keep going and the more and more terms that I add the more and more
16:0916 minutes, 9 secondsit looks like a square wave but also the more terms that we add the more the higher the frequency so this looks like
16:1916 minutes, 19 secondsa nice sharp square wave but the frequency you know their maximum frequency that I'm using to get that is over 100 megahertz so you know in
16:2816 minutes, 28 secondsreality because high frequencies like 115 megahertz are gonna be very susceptible to you know small amounts of capacitance from small amounts of
16:3616 minutes, 36 secondsinductance like we've got in a breadboard circuit we're definitely not going to see you know perfect square waves with you know perfectly steep
16:4316 minutes, 43 secondsslopes like this or anything like that in real life so the question is you know is that a big deal well my last video we looked at this
16:5016 minutes, 50 secondstiming diagram for the 6502 cpu and we figured out that we weren't going to have any problems come complying with all of the constraints that are set out in here but there's one natural timing
16:5916 minutes, 59 secondsrequirement that I kind of glossed over that actually turns out to be one of the hardest constraints to meet and that's you know this time here this T
17:0617 minutes, 6 secondswhich is the fall time and TR which is the rise time of the clock so what is that requirement fall time and rise time
17:1417 minutes, 14 secondswell we flip over here we can see full time rise time is a maximum of five
17:2117 minutes, 21 secondsnanoseconds five nanoseconds is not a lot of time and just to get a picture of that I can add two lines here that are
17:2917 minutes, 29 secondsfive nanoseconds apart so I'll add these two and these are centered around you know five times ten to the minus seventh which is half a microsecond so it's
17:3717 minutes, 37 secondscentered around this point you know sort of half way through which is where we have this transition and then it's bracketed you know plus or minus two and a half nanoseconds basically ten to the
17:4617 minutes, 46 secondsminus nine so you know minus two and a half to two plus two and a half is going to give us a gap here between these two lines of five nanoseconds and so as you
17:5417 minutes, 54 secondscan see you know five nanoseconds is really short so let me zoom in here and see if we can you know see what's going on a little bit better so I'll change the x-axis to go from four times ten to
18:0318 minutes, 3 secondsthe minus seven to six times ten to the minus seven so there we can see things a little bit better and you can see we're
18:1118 minutes, 11 secondsgoing from you know five volts down to zero volts within that five nanosecond window but remember for this signal to exist that we're graphing here this red
18:1918 minutes, 19 secondssignal there must be a component of it that's you know a hundred and fifteen megahertz so if we don't think our breadboard circuits gonna handle 115
18:2718 minutes, 27 secondsmegahertz signal all that well then we shouldn't expect to see a square wave with slopes you know quite this steep so if we go down to you know let's say
18:3418 minutes, 34 secondswe're maximum frequency is closer to you know maybe thirty megahertz you can see here you know even in theory we
18:4218 minutes, 42 secondsdefinitely can't transition from five volts down to zero volts within this five nanosecond window but you know one piece of good news is we don't actually
18:5018 minutes, 50 secondshave to get all the way from five volts down to zero volts in that timeframe you know we just have to get from high to low and it turns out that high is really
18:5918 minutes, 59 secondsanything above about three and a half volts and low is anything below about one and a half volts so really you know
19:0719 minutes, 7 secondssomething like like this would be in spec right because we're going from from the absolute minimum of what's considered high to the absolute maximum
19:1519 minutes, 15 secondsof what's considered low we're doing that within that five nanosecond window so this would technically be in and so maybe that maximum frequency is
19:2319 minutes, 23 secondsreally something more like you know it's hard to see but maybe it's maybe it's like 40 43 45 megahertz and of course
19:3219 minutes, 32 secondsthis is just a model that shows all of the frequencies up to forty five megahertz and then none of the frequencies above that in real life you know we'd still have all of the
19:3919 minutes, 39 secondsfrequencies it's just that as we get higher they become more and more attenuated not to mention phase-shifted as we saw but it you know the point is
19:4819 minutes, 48 secondsthat the model you know isn't perfect here but hopefully it gives you just you know some sort of idea of what's going on the other reality is that this 555
19:5619 minutes, 56 secondstimer clock module that I've been using is not exactly great at meeting that 5 nano second requirement either and it's
20:0520 minutes, 5 secondsbeen working fine if we take a look at it you can see you know this is 5 nanoseconds per division so you know going from you know let's say it's 1 and
20:1420 minutes, 14 secondsa half volts here up to the 3 and a half volts which is actually about as high as it gets is a little bit more than 5 nanoseconds so you know it's not
20:2220 minutes, 22 secondstechnically in spec but it's been working fine so for you know an educational or hobby project like this you know particularly if we aren't running close to the 14
20:3020 minutes, 30 secondsmegahertz limit of the processor or we aren't at any temperature extremes or anything like that yeah there's plenty of Tolerance and and close enough is probably good enough but
20:3920 minutes, 39 secondslet's hook up this 1 megahertz oscillator and measure it and see how close we really are now I've run out of room so I'll need to add another breadboard here you know connect the
Chapter 7: Measuring the clock signal
20:4720 minutes, 47 secondspower rails and add the oscillator here and the oscillator is pretty straightforward you know we just connect power and ground to it so power goes
20:5520 minutes, 55 secondshere to the sort top left pin ground to the bottom right pin over here and that powers it up and then this top right pin
21:0421 minutes, 4 secondswe're just going to get a 1 megahertz square wave coming out of that so let me hook up the power here and we can take a look at that obviously the computer is not going to
21:1221 minutes, 12 secondsdo anything because we have no clock connected to it now let's measure the output of our oscillator so with the oscilloscope probe here rather than
21:2121 minutes, 21 secondsusing the ground lead the best way to measure this because the ground lead I mean this is a wire it's got inductance in it it's gonna have all the same problems that all these other wires have
21:2921 minutes, 29 secondsso to get the best measurement you want to get rid of this you also want to get rid of the clip and you just want to use the probe and then actually this little ring here is
21:3721 minutes, 37 secondsis also ground so you can use this little ground thing stick that on there
21:4421 minutes, 44 secondslike that and then you've got a ground and then the probe so I'll put the probe
21:5121 minutes, 51 secondshere on the output that we want to measure and then the ground thing is just going to connect or sort of you
21:5921 minutes, 59 secondsknow be stuck to the case here and that's that's gonna be ground because the case is grounded so that's the best way to get a really accurate measurement
22:0622 minutes, 6 secondsof what's coming directly out of the oscillator here and if we take a look at that we can see we've got a 1 megahertz square wave here and if we zoom in a
22:1522 minutes, 15 secondslittle bit you can see there is a little bit of overshoot and a little bit of ringing there kind of like we expected but overall it's a pretty sharp edge so
22:2322 minutes, 23 secondslet's zoom in here too so this is now 5 nanoseconds per division so between these vertical lines here these vertical
22:3122 minutes, 31 secondsgridlines is 5 nanoseconds so you can see the actual rise time is much less than 5 nanoseconds for the for the whole
22:3822 minutes, 38 secondsthing we kind of shift things over here so let's say our rise is starting right there we're already up to 5 volts within
22:4722 minutes, 47 secondsabout you know 2 and a half maybe 3 nanoseconds so measuring what's coming directly out of the oscillator like this we've got a really great signal but of
22:5622 minutes, 56 secondscourse we're kind of avoiding as much of the breadboard as possible but with this measurement technique in reality by the
23:0323 minutes, 3 secondstime our signal gets to our processor it might be a degraded a little bit but let's let's take a look at that let's do that so what we'll do is I'll connect
23:1123 minutes, 11 secondsthe clock in to the rest of our clock signal from the rest of our computer so that's there and we'll connect that down to our clock there and so you can see
23:2023 minutes, 20 secondswe're taking the output of the clock and it's going in or directly into both the interface adapter as well as up to the
23:2623 minutes, 26 secondsthe CPU here and so the question is going to be what is our clock look like as it's going into the CPU here so we can do the same thing I can measure get
23:3523 minutes, 35 secondsthis little ground probe into our ground and then get our regular probe into that part of the breadboard and that'll
23:4323 minutes, 43 secondsmeasure the the clock signal up here and if you notice it's it's really not that bad again you know this is five
23:5123 minutes, 51 secondsnanosecond per division here so we're getting you know all the way from zero volts up to five volts in you know maybe it's got taken a little bit more time
23:5923 minutes, 59 secondsyou know maybe this the slopes not quite as steep perhaps I'll edit this video to overlay the two of these so you can so you can really compare but at least to
24:0724 minutes, 7 secondsmy eye looking at this just my memory of what the other one looked like it looks like the slope is a little bit less steep but not terribly so and this is
24:1624 minutes, 16 secondsactually really encouraging because you remember that when we were looking you know theoretically at the just doing the math we needed you know 100 megahertz
24:2424 minutes, 24 secondsplus signals to get from zero volts to 5 volts within 5 nano seconds so this is this is a very steep so we must actually
24:3324 minutes, 33 secondsbe able to maintain those those really high frequency or at least enough of those really high frequency signals to be able to get something like this
24:4024 minutes, 40 secondsso this is very encouraging though of course I've done everything I can to get the best possible case here you know obviously I'm using high-quality
Chapter 8: Fixing the LCD speed
24:4724 minutes, 47 secondsbreadboards these wires are as short as they could possibly be and they route as directly as I could make them route and
24:5524 minutes, 55 secondsI think that is important for the clock circuit here so if you know some of these other signals maybe you know you can have longer wires or whatever but
25:0325 minutes, 3 secondsthe clock signal is one where you know because the datasheet has that spec of 5 nanosecond rise time 5 nanosecond fall time in order to meet that spec it seems
25:1225 minutes, 12 secondslike it's worth you know going to a little bit of extra effort to make those connections nice and neat and as short as they need to be so everything looks
25:1925 minutes, 19 secondsgood and we're running a clock at 1 megahertz so let's reset and it looks
25:2725 minutes, 27 secondslike there is still one problem which is the our program to display hello world doesn't actually seem to be working anymore so if we reset you know we could try to
25:3525 minutes, 35 secondsdisconnect reconnect power but it's just not working though it is sort of doing something so let me actually disconnect and reconnect power disconnect this
25:4425 minutes, 44 secondsreconnect it and you can see the LCD comes up and it's not initialized but if we reset the computer so the hello world
25:5225 minutes, 52 secondsprogram runs you can see the LCD does appear to initialize you know it gets set to to line mode the carcere shows up but it doesn't do anything else
26:0026 minutesso it looks like there still might be some sort of problem running the computer at this higher speed of one megahertz so what's going on well
26:0926 minutes, 9 secondsthere's something I remember seeing in the datasheet for the LCD controller you know a while ago when we first hooked it
26:1626 minutes, 16 secondsup and that is that there there are several places in the datasheet where it says you have to be sure that it's not in the busy state before sending an
26:2426 minutes, 24 secondsinstruction right and when instructions being executed no instruction other than a busy flag read instruction can be executed the busy flag is set to 1 when
26:3326 minutes, 33 secondsinstructions being executed check it to make sure it's zero before sending in another instruction you know be sure it's not in the busy state before sending instruction and at the time we
26:4126 minutes, 41 secondsfirst hooked the LCD module up I kind of glossed over this because we're running the clock so slowly that there was basically no chance that the LCD would still be executing one instruction by
26:5026 minutes, 50 secondsthe time we sent it the next instruction in fact I don't even know if I mentioned at the time but I do remember seeing this in the datasheet and making a mental note that I could you know
26:5826 minutes, 58 secondsprobably ignore it while we were running the clock really slowly but that eventually I need to come back and actually add the code to read the busy flag and wait before sending each
27:0627 minutes, 6 secondsinstruction or character to the LCD module but now that we've got a good clock signal it looks like everything else is working because the LCD is being
27:1527 minutes, 15 secondsinitialized in the first instructions sent to the LCD is the one that initializes it and sets it to two line display mode you puts it in this state it's just that all the rest of the
27:2327 minutes, 23 secondsinstructions are probably coming too quickly before it's ready for any of them so these instructions you know turning the display on cursor on clearing the display these party aren't
27:3127 minutes, 31 secondsactually working even though the cursor is on and the display is cleared it's just that those are the defaults when the LCD first powers on anyway and then
27:3927 minutes, 39 secondsof course these commands were it actually prints each character aren't working either you know all of these instructions are being sent so quickly that the LCD isn't actually done
27:4727 minutes, 47 secondsexecuting the first instruction before the rest of them are sent and that's because we don't have any code to check for that busy flag and wait to send the next instruction and the LCD is ready
27:5427 minutes, 54 secondsand at 1 megahertz it's just going too fast for the LCD so since we've got a good clock signal I I think all we need to do is just add the check for the busy
28:0228 minutes, 2 secondsflag and we can do that entirely in software and that's what I'm going to do in the next video and remember if you want to follow along with these videos you can get all the parts I'm using over
28:1028 minutes, 10 secondsat my website Eater net slash 6502 and for now at least we're still able to ship kits during the ongoing quran virus
28:1728 minutes, 17 secondsat pandemic and I'll keep my website up to date if that changes but you know if you're stuck inside looking for something to do got you covered
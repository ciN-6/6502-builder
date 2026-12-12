Chapter 1: Introduction to serial
0:000 secondsa while ago I built this little breadboard computer and now I want to connect an rs-232 serial interface to it and these serial interfaces used to be
0:077 secondsubiquitous on computers for connecting to modems and printers and mice and whatnot but nowadays everything's USB and you typically need a USB adapter
0:1515 secondslike this if you want an rs232 Port but there still tend to be Niche devices that use the serial interface like this router that has a console Port this is
0:2222 secondsactually a Serial interface and with the right adapter we can connect this to a computer and use a Serial terminal program to log in configure and
0:3131 secondstroubleshoot this router using a basic text interface and that's what I want to add to my breadboard computer a serial connection that I can use to create a
0:3838 secondsbasic text interface like this it's called rs-232 because it was originally recommended standard 232 back when it was introduced in 1960 and that's still
Chapter 2: Understanding the standard
0:4747 secondsoften how it's referred to and I'll often call it that but it's now officially called tia232 and if you want to read the actual standard you can get your very
0:5555 secondsown copy for just 156 dollars here's my copy and as it turns out much of what's in here isn't relevant to any modern or
1:041 minute, 4 secondseven any really widespread historical implementation of rs-232 for example you know the standard requires this 25 pin connector and while
1:121 minute, 12 seconds25 pin connector was common at one point even then most of the pins were unused but the ti-232 standard actually defines
1:191 minute, 19 secondsfunctions for almost all of the pins here are all the pin functions for the 25 pin connector and since most of these pins were never used widely many
1:271 minute, 27 secondsmanufacturers started using nine pin serial connectors for cost savings but it's sort of interesting to look at what the original standard contemplated so of
1:341 minute, 34 secondscourse you've got transmit data and received data as you'd expect but in addition to that the original standard had a secondary transmit data
1:431 minute, 43 secondsand secondary receive data and in fact if you look at all some of the other control signals there's secondary versions of those as well
1:511 minute, 51 secondsand to the standard technically has an entire secondary data channel so there's actually two separate serial interfaces on this on this connector another thing that's interesting is that
2:002 minutesrs232 is generally notable for not including a clock and you'll see more about that here in a minute but it's interesting that the standard actually
2:072 minutes, 7 secondsdoes include some clock signals here and I've never seen these used but it's just sort of interesting that they're included in the standard and then
2:162 minutes, 16 secondsfinally there's a couple extra pins for doing loopback testing so there's some test functions but as far as I know none of these things were ever widely used in
2:242 minutes, 24 secondsfact most of the signals on the nine pin connectors aren't strictly necessary either as you'll see and that nine pin connector was eventually standardized as Tia 574.
Chapter 3: DTE and DCE device types
2:352 minutes, 35 secondsanyway as the standard would suggest rs-232 is an interface between data terminal equipment or DTE on one end and
2:432 minutes, 43 secondsdata circuit terminating equipment or dce on the other the idea is you'd have a communication Circuit of some sort you know it could be a phone line a lease
2:512 minutes, 51 secondsline something like that and then on each end of the circuit you'd have data circuit terminating equipment or dce you know a common example of a dce might be
2:592 minutes, 59 secondsa modem and then connected to the dce is a computer which is the data terminal equipment or DTE and then the rs-232
3:063 minutes, 6 secondsstandard just covers what's going on physically and electrically between these two devices but it's common to just ignore all this other stuff and
3:143 minutes, 14 secondsthink of rs-232 as just a Serial interface between any two devices in my case I've got this serial USB adapter connected to a laptop on one end running
3:223 minutes, 22 secondssome terminal software so this end is the DTE data terminal equipment so that makes the thing I want to connect it to the 6502 breadboard computer over here
3:303 minutes, 30 secondsthe dce and it's important because the different pins are defined as going in particular Direct like receive data on pin 2 or
3:373 minutes, 37 secondstransmitted data on pin three all these terms are defined by the standard from the perspective of the DTE so transmitted data on pin 3 would be
3:473 minutes, 47 secondsdata transmitted by the DTE or in my case the laptop and received by the dce or or the breadboard computer
3:553 minutes, 55 secondsin fact I can hook an oscilloscope up to pin 3 to see what data is transmitted so pin 3 is transmit data and then pin 5 is
4:024 minutes, 2 secondsa signal ground and so with transmit data and Signal ground hooked up to the scope let's take a look at what the voltage is across those pins when we connect this
Chapter 4: Electrical characteristics
4:114 minutes, 11 secondsso as soon as I connect it I see that the voltage drops down to actually a negative value because right here is ground that's our reference value and it
4:194 minutes, 19 secondsdrops down to a negative voltage and if we go let's see here okay so this is two volts per division
4:264 minutes, 26 secondsso two four six so maybe a little over six volts negative so now if I pull up my terminal program and just start pressing some keys to try to transmit
4:344 minutes, 34 secondsdata nothing shows up on the terminal and that's because the receive data pin isn't hooked up to anything here the terminal is only going to show data that's received by the DTE
4:414 minutes, 41 secondsbut if I look at the scope while I'm transmitting data we see there is actually data being transmitted and the scope is seeing it as a voltage across those lines
4:494 minutes, 49 secondsso let's try to capture one of those so if we do a single shot here and then I just press a key that transmits one character and we
4:584 minutes, 58 secondscan see it on the scope here and so it's interesting to note that ground is right here this right in the middle here so the voltages we're seeing are either you know negative
5:065 minutes, 6 secondssix or seven volts or like positive seven volts if we look at the standard under electrical characteristics we can see
5:135 minutes, 13 secondsthat the signal should be considered in the marking condition when the voltage is more negative than minus 3 volts and it should be considered in the spacing
5:225 minutes, 22 secondscondition when the voltage is more positive than 3 volts and it says the region between plus and minus three volts as defined as the transition
5:285 minutes, 28 secondsregion and the signal state is undefined so we see here it's below negative three volts and here it's above 3 volts positive so the standard calls this the
5:375 minutes, 37 secondsmark condition down here and this is the space condition up here and the terms Mark and space actually come from the era of telegraphs and paper tape where a
5:465 minutes, 46 secondsmark would literally be a Mark or a hole or something in the paper tape and a space would be nothing or just a lack of a mark on the tape but here the mark
5:545 minutes, 54 secondssymbol is a negative voltage which means a binary one and a space is represented by a positive voltage which means a binary zero
6:026 minutes, 2 secondsso if we look at this we can see it looks like it's sort of stuck in that one state and then we get a zero or maybe a couple zeros and then a one and
6:096 minutes, 9 secondsthen some more zeros and then a one or maybe a couple ones and then a zero or a couple zeros and it's actually kind of hard to know
6:176 minutes, 17 secondshow many bits we've got since I'm just kind of guessing that maybe that's one bit there and that's actually a limitation of the way that rs232 works
Chapter 5: The importance of timing
6:246 minutes, 24 secondsthere is no separate clock to tell us where each bit is you know you can compare that to some of the other protocols we've looked at on this channel with SPI there's a separate pin
6:336 minutes, 33 secondswith a clock and each positive transition of the clock tells you when to read a bit off the data line likewise USB and ethernet encode data in a way
6:416 minutes, 41 secondsthat you can recover the clock from the data signal but with rs-232 there is no information encoded in this signal that tells us where each bit is
6:486 minutes, 48 secondsyeah the only way to know is that both ends of the connection have to agree on the data rate so on the computer where I'm transmitting the terminal program
6:566 minutes, 56 secondshas a setting for baud rate and bod refers to symbols per second so in this case each bit is a symbol so this is set
7:037 minutes, 3 secondsto 9 600 bits per second and if we take one divided by 9600
7:107 minutes, 10 secondsthat gets us about one bit every 104 microseconds so if we set the scope to let's say 200
7:197 minutes, 19 secondsmicroseconds per division then 104 microseconds would be about half of a division so each of these divisions here
7:257 minutes, 25 secondswill be about two bits so just kind of eyeballing it here it looks like we've got so these are all ones and then we get zero zero one zero zero zero zero
7:357 minutes, 35 secondsone zero and then one and then it just stays as a one there and I'm just kind of eyeballing one bit
7:427 minutes, 42 secondsevery 100 microseconds or so based on these tick marks even though the bits are really being sent every 104 microseconds now does that really matter
7:517 minutes, 51 secondsum well eventually yes it does so here's an illustration of the importance of having clock synchronized between the transmitter and receiver so
7:587 minutes, 58 secondsthe blue here represents some transmitted data and it's just uh you know alternating bits zero one zero one zero one
8:058 minutes, 5 secondsand the red here indicates the receiver and its clock when it reads each bit so as time progresses here we can see the
8:148 minutes, 14 secondsreceiver reading each bit right on time and so if the transmit clock is different then you can see that kind of skews that data but it can be actually
8:228 minutes, 22 secondsquite a bit different here and we'll still receive the same bit and same thing for the receive clock if the receive clock varies actually quite a
8:318 minutes, 31 secondsbit from 9600 the receiver is still going to receive the same bit but as we get out here further in time so if we come out to one of these other bits out
8:388 minutes, 38 secondshere to the right you can see even a fairly small variation in the transmit clock will cause the receiver to miss that bit and read the wrong value
8:468 minutes, 46 secondssimilarly any difference in the receiver's clock when it samples that bit can also cause it to read the wrong value and of course if both clocks are
8:548 minutes, 54 secondsoff by the same amount it kind of cancels each other out and works out but if one clock is a little fast one clock's a little slow we'll read the wrong bit and you can see
9:029 minutes, 2 secondsthis is just after 45 bits and I've got still got a fairly big difference but any difference whatsoever between the transmit clock and the received clock will eventually cause a problem and
9:119 minutes, 11 secondscause some corrupted data and what we call a clock slip now some communication protocols handle this by requiring that both the sender and receiver have
Chapter 6: Character framing
9:189 minutes, 18 secondsextremely precise timing you know using atomic clocks or GPS clocks or something that's just guaranteed to be 100 accurate but rs-232 doesn't require that
9:289 minutes, 28 secondsinstead it uses the first bit to re-synchronize the clocks for every byte that's sent that way as long as the clocks are close enough to line up for
9:359 minutes, 35 seconds10 bits or so it's okay if they're not perfectly in sync so if we look at what we've got here the line is held at a negative voltage when it's idle
9:439 minutes, 43 secondsand then when I transmit a character this first bit is this positive voltage here and that's always how every character starts the first bit is called
9:509 minutes, 50 secondsa start bit and the line goes positive for one bit time which is half a division here then the the next eight bits just make up
9:589 minutes, 58 secondswhatever byte is being transmitted and it's sent least significant bit first so we've got a zero followed by a
10:0510 minutes, 5 secondsone zero zero zero zero followed by another one then a zero
10:1110 minutes, 11 secondslike that and this corresponds to a 4 2 in HEX which is the ASCII value for a
10:1810 minutes, 18 secondscapital B and that is in fact the the character I pressed when I transmitted this as a capital B and then following that is at least one bit time where
10:2710 minutes, 27 secondswe're back at a negative voltage and that's a stop bit and so it'll stay low or stay negative I guess for one bit time and then either stay low like that
10:3510 minutes, 35 secondsor after one bit time it can go high again or go positive again I should say as another start bit for the next character and just like the data rate
10:4310 minutes, 43 secondsall this has to be agreed to ahead of time so here's a configuration for my terminal program and we've got the data rate of 9 600 bits per second and there
Chapter 7: Terminal configuration
10:5110 minutes, 51 secondsalways has to be a start bit at the beginning of every character to synchronize the timing but then we can actually configure the number of data bits now in our case we've got eight data bits which is why I decoded it the
11:0011 minutesway that I did with eight bits but you know we could set that to whatever we want as long as the transmitter and receiver agree on it then following the data bits we have the option of
11:0811 minutes, 8 secondsincluding a parity bit and you can check out my other videos on parity for more about how that works but it's just an extra bit that gets sent for error
11:1511 minutes, 15 secondsdetection that we can either ensure that there's an even number of ones an odd number of ones or apparently we can either have we can always have that
11:2211 minutes, 22 secondsextra parity bit set always to a Mark or always to a space always a one or always a zero kind of strange to use either of those options but in our case we're not sending a
11:2911 minutes, 29 secondsparity bit at all and then we can set the number of stop bits at the end and remember the stop bit basically just translates into the minimum amount of idle time between characters so in our
11:3811 minutes, 38 secondscase just one bit time so with this configuration to send an entire character takes 10 bits we've got the start bit we've got eight data bits and
11:4611 minutes, 46 secondsthen one stop bit so at 9 600 bits per second that means we can send 960 characters per second in a future video I'll show you how to
11:5411 minutes, 54 secondsuse some specialized chips that are designed for interfacing with rs-232 but for now I'm just going to use a transistor to convert the signal we've got into a normal 5 volt logic signal
Chapter 8: Hardware interfacing
12:0312 minutes, 3 secondsso here's the rs-232 signal coming in and when it's a negative voltage over here current would want to flow through the transistor from ground to the negative
12:1112 minutes, 11 secondsvoltage but the transistor is not going to allow that to happen so no current is going to flow base to emitter meaning the transistor is going to be turned off
12:1912 minutes, 19 secondsand so this pin here would be floating meaning that this resistor is going to pull the output to a plus 5 volts but when the input over here is a
12:2812 minutes, 28 secondspositive voltage then current can flow from that positive voltage from the base to emitter down to ground here and current flowing through that will turn
12:3512 minutes, 35 secondsthe transistor on which will then pull the collector down to ground as well pulling the output to zero volts so let's build that here's the transistor
12:4512 minutes, 45 secondsI'll connect the emitter to ground then we have our input from the rs-232 transmit data pin going through a 10K
12:5212 minutes, 52 secondsresistor to the base and the outputs pulled High through another 10K resistor
12:5912 minutes, 59 secondswith that connected let's hook up the scope to see if it's working as we expect so now I've got Channel One connected to the rs-232 transmit data like before and
13:0913 minutes, 9 secondsthen Channel 2 is connected to the output of the transistor and we can see that uh yeah oh we got a bad connection here
13:1713 minutes, 17 secondsthere we go so we can see channels one the rs-232 is Idle sitting at a negative voltage like that and if we look at
13:2413 minutes, 24 secondsChannel 2 let's move move that down here there we go channel one will move up a little bit so we can see channel two
13:3213 minutes, 32 secondsthis is ground and then each division is 5 volts so we can see Channel 2 sitting at plus five volts channel one is sitting at now a negative voltage
13:3913 minutes, 39 secondsnow let me capture a character actually let's single shot here capture a character and that looks good
13:4813 minutes, 48 secondsso the start bit is here and the transistor turns on at that point pulling this to ground and then you can see our signal switches between ground and 5 volts indicating either zeros or
13:5713 minutes, 57 secondsones instead of a positive voltage and a negative voltage we get zero or zero volts and five volts indicating our zeros and ones so that'll work perfectly to connect one of the i o pins on the
14:0514 minutes, 5 seconds6522 so I'm going to connect it to bit six on Port A here and I'll talk about Y in just a second now let's see if we can
Chapter 9: Programming the computer
14:1314 minutes, 13 secondsdetect data coming in on that pin I'll start with some code for the bread cord computer that just initializes the LCD screen and I've got a routine in here
14:2014 minutes, 20 secondsfor printing characters to it so it's bit six on Port A that we connected the transmit data line to so let's set that bit to input and the reason I chose bit six is
14:2914 minutes, 29 secondsbecause I can use the bit instruction to check for changes on that bit so the bit test instruction sets the zero flag based on ending the accumulator but we
14:3714 minutes, 37 secondsdon't care about that what it also does is it sets the negative flag and the zero or the Overflow flag rather based
14:4414 minutes, 44 secondson bit 7 and 6. so it'll basically just copy bit six here into the Overflow flag and so why do we care about that well
14:5214 minutes, 52 secondsthere's also this bvc and bvs which will Branch if the Overflow flag is zero or Branch if the Overflow flag is is one so
15:0015 minutesthat makes it very easy for us to read that bit in to bit six using the bit instruction and then branch either if it's set or if it's or if it's cleared
15:0815 minutes, 8 secondsso we can easily create a loop waiting for a start bit we just do a bit test on Port A
15:1515 minutes, 15 secondswhich among other things puts port a bit six into the Overflow flag then we can Branch if overflow is set
15:2215 minutes, 22 secondsback to our X weight this will sit in a loop as long as the input signal is high which it is while it's idle here so just keep looping
15:3115 minutes, 31 secondsuntil we get to the start bit if we drop out of the loop that means we're getting a character of data so for now let's just print an x on the screen
15:3715 minutes, 37 seconds[Applause]
15:3915 minutes, 39 secondsand then loop back up to wait for the next character so let's save this
15:4315 minutes, 43 seconds[Applause]
15:4615 minutes, 46 secondswe'll assemble it and write it to the eprom there we go I'll put the eprom back in
15:5415 minutes, 54 secondsand reset and we're getting nothing but X's so what's going on here did I
16:0216 minutes, 2 secondsdid I do something wrong oh I see what I did here okay so this is I'm continuing this loop as long as the
16:1116 minutes, 11 secondsOverflow flag is clear but really I want to continue in the loop while the Overflow flag is set so bvs Branch or overflow is set back to here to stay in
16:1916 minutes, 19 secondsthis Loop let's try that okay let's try this one so we'll put the problem back in get it aligned correctly
16:2816 minutes, 28 secondsreset okay so now it's not printing anything but if I go to my terminal I hit a key we get some x's and actually we get more
16:3716 minutes, 37 secondsthan one X if I hit a key again we get a few more X's so it's detecting when it's receiving a bit and I guess as long as it's getting zeros somewhere in there it
16:4516 minutes, 45 secondsprints X's as fast as it can so I guess that tells us we're getting something here so now that we can detect that we're receiving something let's try to decode what it is so instead of just
Chapter 10: Decoding received data
16:5316 minutes, 53 secondsprinting an X let's create a loop to receive eight bits we'll put an 8 into the X register and then start a loop to read each bit and after we read the bit
17:0117 minutes, 1 secondwe'll decrement X and then we'll Branch if X is not equal to zero back up to read bit so whatever we put in here is going to be executed eight times so now to read
17:1017 minutes, 10 secondseach bit and assemble the full byte we can again do a bit test for Port A which will put port a bit six into the
17:1917 minutes, 19 secondsOverflow flag but to assemble the byte we need something like the rotate left or rotate right instruction these instructions take the carry bit and
17:2717 minutes, 27 secondsshift it into the a register shifting all of the bits in the a register over as well in our case since rs-232 sends
17:3517 minutes, 35 secondsthe least significant bit first we want rotate right which will rotate the carry bit into bit seven so the first bit we receive will eventually get rotated all
17:4317 minutes, 43 secondsthe way over to bit 0 and the last bit we receive will end up as bit seven so we'll do a rotate right here to rotate the a register right putting the carry
17:5217 minutes, 52 secondsflag as the new most significant bit the problem here is we just read the bit into the Overflow flag here but rotate right needs it in the carry flag
17:5917 minutes, 59 secondsunfortunately I don't think there's an easy way to read it directly into the carry flag so we'll need a little bit of if then logic here so after we read into
18:0718 minutes, 7 secondsthe Overflow flag we can Branch if overflow is set which means we received the one so if we get to receive one we
18:1418 minutes, 14 secondscan set the carry flag because we read a 1 and so we want to put a 1 into the carry flag otherwise we won't take this branch and
18:2118 minutes, 21 secondswe'll drop down here and we can clear the carry flag
18:2418 minutes, 24 seconds[Applause]
18:2518 minutes, 25 secondsbecause we read a zero and we want to put a zero into the carry flag and then after that we need to skip down so we'll jump to receive done which is down here
18:3518 minutes, 35 secondsnow when we get to the rotate right here the carry flag will have whatever bit we just read and it'll get rotated into the a register and after we go through this
18:4218 minutes, 42 secondsLoop eight times all eight bits are now in the a register in the right order so now we can call the print character server team to print the a register to
18:5118 minutes, 51 secondsthe screen to show which character we received and then of course we've got our jump backup to receive weight to start it all over and wait for the receive the next character
19:0019 minutesand so this will read 8 Bits into the a register and print out the result the problem is that it reads the bits as fast as it can it completely ignores the
19:0719 minutes, 7 secondstiming so remember at 9 600 bits per second we actually need to read the bits exactly every 104 microseconds
19:1519 minutes, 15 secondsor at least pretty close to exactly that but this code is reading it as fast as possible so somewhere we need to add a delay basically before reading each bit
Chapter 11: Timing analysis
19:2419 minutes, 24 secondsand I'll go down here and Define that subroutine and the delay routine can basically just be a loop that Loops a certain number of times to create a
19:3119 minutes, 31 secondscertain size delay so we'll use the X register to count the times through the loop so we'll push X onto the stack and then we'll pull it off before we return from the subroutine and then we need to
19:4019 minutes, 40 secondsload x with some value depending on how many times we want to go through the loop and then we'll create the loop
19:4819 minutes, 48 secondsand decrement X each time through the loop and keep looping until X is zero question though is how many times do we
19:5619 minutes, 56 secondsneed to go through this Loop to get to that 104 microsecond delay between each bit well it's a bit more complicated because we can't just consider how long the loop takes we have to consider how
20:0520 minutes, 5 secondslong all of the code that runs while we're reading each bit takes and and how long each of those instructions takes so here's all the code and from the 6502
20:1320 minutes, 13 secondsdata sheet I was able to look up how many clock cycles each instruction takes so the jump subroutine takes four clock Cycles the bit test takes four o'clock
20:2120 minutes, 21 secondsCycles this Branch takes either three or four clock Cycles depending on whether we are branching or not so depending on whether we read a 1 or read a zero and
20:3020 minutes, 30 secondsso actually our code path splits here so that's why I've got these two columns so if we got a zero then we're not taking this Branch it only takes three clock
20:3820 minutes, 38 secondsCycles we clear the carry flag and then it's four clock Cycles to jump down here to the receive done and then the rotate
20:4620 minutes, 46 secondsis two clock Cycles decrement is two clock cycles and then this Branch back up to read the next bit is another three clock cycles and then we start that over
20:5320 minutes, 53 secondsagain if the bit we're receiving happens to be a one then it's a little bit different it's still four clock cycles for this subroutine to jump to the bit
21:0121 minutes, 1 seconddelay four clock Cycles to read the bid in and then four clock Cycles here because we're now we've received a one and so
21:0921 minutes, 9 secondswe're jumping down here so we don't execute these instructions instead we just set the carry bit and would continue on so what I did is I added two
21:1721 minutes, 17 secondsno op instructions and these two no op instructions take two clock cycles each and that kind of accounts for makes up or sort of evens out the fact that here
21:2521 minutes, 25 secondswe have to do this extra jump which takes four clock Cycles uh when we go through this path versus when we go through this path so if I add those two
21:3321 minutes, 33 secondsclock Cycles then that makes these two different conditions take about the same amount of time so we can add all that up to see how much time that takes but we
21:4121 minutes, 41 secondsalso have to consider how much time we actually spend in our bit delay so our bit delay subroutine that we just wrote we've got three clock Cycles to push X onto the stack two clock Cycles to
21:4921 minutes, 49 secondsinitialize whatever our counter is going to be and we need to figure out what that is um and then in our Loop the things if we you know however many times we go
21:5721 minutes, 57 secondsthrough this Loop each time through the loop we decrement and we Branch if not equal to zero that total in total takes five clock Cycles and then of course to
22:0522 minutes, 5 secondsreturn from the subroutine we pull X back off this deck and return from the subroutine is six so if we add all this up depending on whether we received a
22:1222 minutes, 12 secondsone or a zero is going to take 39 or 40 clock Cycles so very very similar once I added these no Ops plus depending how
22:2022 minutes, 20 secondsmany times we go through this Loop five additional clock cycles per time through the loop so if we've got 39 clock Cycles Plus
22:2822 minutes, 28 secondsfive clock cycles per time through the loop and we want that to equal 104 clock Cycles because we've got a one megahertz processor so conveniently every clock
22:3622 minutes, 36 secondscycle is one microsecond so 104 clock Cycles is 104 microseconds we basically just need to solve for x and so 5x
22:4422 minutes, 44 secondsequals 65 x equals 13. so if we go through this Loop 13 times
22:5022 minutes, 50 secondsthen every time through this whole this whole bit receiving process including this Loop going 13 times is going to take
22:5822 minutes, 58 secondseither 104 or 105 clock cycles and with a one megahertz clock each clock Cycle takes one microsecond and so it'll take pretty close to 104 microseconds to
23:0723 minutes, 7 secondsreceive each bit and so let's set X here to 13. and that should ensure that we're taking right around 104 microseconds from when we get the initial start bit
23:1523 minutes, 15 secondsto when we read each each individual bit so that'll ensure that we're taking right around 104 microseconds for when we receive this beginning of the start
23:2323 minutes, 23 secondsbit to end when we read each bit and we read it every 104 microseconds but that still is a small problem you know we've got the timing between bits
Chapter 12: Finalizing the connection
23:3123 minutes, 31 secondsright but if we're reading right at the beginning of the bit we could be reading right on the boundary between bits so if we're you know we're starting right when
23:3823 minutes, 38 secondsthat start bit starts 104 microseconds 104 microseconds we're reading right here you know if we're just a little bit before a little bit
23:4623 minutes, 46 secondsafter we're going to get a different value there so what we should do is when we receive that start bit we should wait half a bit time and then go every 104
23:5523 minutes, 55 secondsmicroseconds so we're reading in the middle of each bit that way we don't end up reading on the boundary of a bit so let's add a delay right here at the top
24:0324 minutes, 3 secondsright after we detect the start bit to wait half a bit time so that we're sampling mid bit and then that subroutine will be
24:1124 minutes, 11 secondsbasically the same as the bit delay subroutine so I'll just go ahead and copy that whole bit delay subroutine make a copy and we'll just change this to half bit delay
24:2024 minutes, 20 secondsand it'll basically be just the same except instead we'll wait for just half the time so if we go back up
24:2924 minutes, 29 secondswe detect the start bit here we wait for half a bit time then we actually get in here we wait for an entire bit delay before we read the
24:3724 minutes, 37 secondsfirst bit so from the start of the start bit we're actually waiting one and a half bit times so we basically skip the start bit and then read the middle of
24:4524 minutes, 45 secondsthe First Data bit which is perfect and then we Loop and read the middle of each subsequent data bit and as we read
24:5224 minutes, 52 secondseach of those bits we rotate them into the a register and once we've read all eight bits we print whatever's left in the a register as the character that we
25:0025 minutesjust received and I guess if we want we could add another bit delay here to account for the Stop bit though there's really no need to read it or check it or
25:0725 minutes, 7 secondsanything then we go back up and wait for another start bit so let's give this a try I'll assemble the program
25:1725 minutes, 17 secondsoh we need to tell it Dash C02 to support the push X and pull X instructions which are newer instructions and I'm writing it to the
25:2625 minutes, 26 secondseprom all right so let's pop the eprom back in I'll reset
25:3425 minutes, 34 secondsand now let's try typing some characters into the terminal program and look at that we're properly receiving decoding and displaying them on the screen that's awesome
25:4225 minutes, 42 secondsobviously we've only got data going one way and as I alluded to earlier there are better ways to do this but I'll be exploring that in future videos for now
25:5025 minutes, 50 secondsI just want to thank all my patrons for helping to make these videos possible and remind you that you can check out either.net 6502 for more info schematics
25:5925 minutes, 59 secondsand data sheets or if you'd like to get a kit and try any of this out for yourself I certainly encourage that

Sync to video time
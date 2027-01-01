#version 330
// Two strips hold the station tiles at twice the density of the sky and sea.
// Read back top-to-bottom so FNA can upload the result without a CPU flip.
bool atlas,repaint,lightStrip;
uniform float atlasStart,stripHeight;
uniform vec4 closeStrip; // start row, split column and two source offsets (tiles)
uniform sampler2D photo,roomTex,canopyTex,cabinTex;
uniform float painted,paintedLights,detailMix;
uniform vec4 lightOffsets;
uniform sampler2D lampTex,signalTex;
uniform float opening;
uniform float time;
uniform float strength;
uniform vec2 resolution,viewport;
out vec4 frag;

const float horizon=.665;
const float eye=.335;
const float aspect=1.777;
const vec2 travel=vec2(.820,-.57236);
const vec2 along=vec2(.57236,.820);
float gauss(float s){return exp(-s*s);}

// Travelling solitary surface displacement in metre-like world units.
// A slowly tapering crest, slight refraction by currents, and small crossing ripples.
uniform float tide;
float level(vec2 p,float s,float crest) {
 vec2 rel=p-vec2(.01,1.765);
 float a=dot(rel,along);
 float b=dot(rel,travel)-crest;
 float bend=.081*a*a+.010*sin(a*8.+1.7*s)+.0032*sin(22.*a-3.*s+1.2);
 if(tide>1.5){
   bend+=.021*sin(7.7*a+1.6*s)+.011*cos(16.*a+2.1*s)+.005*sin(37.*a-5.6*s);
 }
 float d=b-bend;
 float fade=gauss((a-.045*sin(s*3.))/.505);
 float w=(.059+.008*cos(a*6.-2.*s))*(1.+.24*s);
 if(tide>1.5)w*=1.19+.11*sin(12.*a+3.*s);
 float core=gauss(d/w);
 float shoulder=gauss((d+.066)/(.155+.015*s));
 float height=.00215*(.91+.085*cos(11.*a+4.*s)+.045*sin(36.*a-8.*s));
 float textureRipple=.000026*sin(156.*d+18.*a+4.*s)*sin(49.*a-11.*s)*gauss(d/.092);
 if(tide>1.5){
   height*=.95+.13*cos(13.*a-5.*s)+.09*sin(29.*a+4.*s);
   shoulder+=.52*gauss((d+.206+.021*sin(7.*a+s))/.071);
 }
 return (height*(core+.46*shoulder)+textureRipple)*fade;
}
vec3 skyRay(vec3 ray){
 vec2 look=vec2(.5+ray.x/(aspect*ray.z),horizon-ray.y/ray.z);
 look.y=min(look.y,.585);
 return textureLod(photo,look,2.55).rgb;
}
const float tau=6.28318530718;
float hash2(vec2 v){
 vec3 a=fract(v.xyx*vec3(.1031,.1030,.0973));
 a+=dot(a,a.yzx+33.33);return fract((a.x+a.y)*a.z);
}
float flow(vec2 v){
 vec2 b=floor(v),f=fract(v);f=f*f*(3.-2.*f);
 return mix(mix(hash2(b),hash2(b+vec2(1,0)),f.x),mix(hash2(b+vec2(0,1)),hash2(b+1.),f.x),f.y);
}

uniform sampler2D dayTex,duskTex,firstTex,blueTex,trainTex;
uniform float hour,trainTime;
uniform vec4 w; // day, peach, early blue, twilight
uniform float dark,dawn,afterglow,starsOn,seaOn,pass;
vec2 surfaceMove=vec2(0.);
uniform float holdWind;
float shade(vec2 p){
  // Trace the sunward cloud bank onto a shared sea plane, with a much
  // larger footprint in the distance than immediately in front of the pier.
  float t=mod(hour+17.,120.)-65.;
  float holdExtra=.016*(1.-exp(-holdWind/16.));
  vec2 map=vec2(.51+(p.x-.5)*(.85-.195*p.y)+.092*(p.y-.58),.178+.125*p.y);
  map.x-=(t*.001+holdExtra)*1.31;
  float density=smoothstep(.265,.565,textureLod(blueTex,map,5.65).r);
  vec2 air=vec2(1.48*p.x+.13*p.y,.44*p.y)-vec2(t+holdWind,0.)*.003;
  float n=flow(air*4.9+vec2(.2,.1));
  float body=flow(air*2.7+vec2(.03,.61));
  // Short, diffuse afternoon shadow, from offshore to the sheltered water.
  float wave=(p.x+.47*p.y+.14*(n-.5))-(hour-19.)*.092+.54;
  float passBy=gauss(wave/(.315+.113*body));
  float skyCover=.40*density*(.34+.66*body)+.21*smoothstep(.34,.71,n);
  return clamp((.78*passBy+skyCover)*(1.-smoothstep(89.,98.,hour)*(1.-smoothstep(107.,113.,hour))),.0,1.);
}
float flare(vec2 p,vec2 c,vec2 rad){
 vec2 v=(p-c)/rad;return exp(-dot(v,v));
}

// Starlight at the eastern horizon is lost first. In the water the
// last brighter pinpoints survive after the reflected sky is already clear.
float glintVisibility(float stage,float magnitude,float skyLight){
 float cutoff=mix(.46,.015,magnitude)+skyLight;
 return smoothstep(cutoff,cutoff+.48,stage);
}
float stars(vec2 p,float size,float seed,float stage){
 vec2 grid=p/size+seed;
 vec2 cell=floor(grid);
 float a=hash2(cell+seed);
 if(a<.39)return 0.;
 vec2 loc=.15+.7*vec2(hash2(cell+13.),hash2(cell+43.));
 vec2 d=(fract(grid)-loc)*size;
 float b=hash2(cell+91.);
 float glow=smoothstep(.8,1.,a);
 float r=.49+.49*b+.3*glow;
 float q=dot(d,d)/(r*r);
 if(q>55.)return 0.;
 float magnitude=.14+.55*b*b+.31*glow;
 float show=glintVisibility(stage,magnitude,0.);
 float cycles=2.+floor(a*4.);
 float twinkle=.89+.087*cos(tau*(a+time*cycles/18.))+.023*sin(tau*(b+time*7./18.));
 return magnitude*twinkle*(exp(-q)+.081*exp(-q*.084)*glow)*smoothstep(.39,.66,a)*show;
}
vec3 starField(vec2 uv,float veil){
 vec2 p=(uv-vec2(.56,-.35))*resolution;
 float angle=.00082*(hour<14.?hour+120.:hour)-.092;
 p=mat2(cos(angle),-sin(angle),sin(angle),cos(angle))*p;
 float n=flow(p*.004);
 float stage=starsOn*(.875+.125*dark)-dawn*.34*gauss((uv.x-.77)/.44)*smoothstep(.02,.64,uv.y);
 float a=stars(p,26.,34.,stage)*(.53+.79*n)+stars(p,13.,12.,stage)*.52*smoothstep(.21,.82,n);
 float b=stars(p,56.,61.,stage);
 float extinction=smoothstep(.01,.85,veil);
 return (vec3(.56,.73,1.)*a+vec3(.98,.91,.83)*b)*(.026+.974*extinction)*(.49+.68*dark)*(1.-smoothstep(.405,.653,uv.y));
}

// The visible day is a single downwind pass. The pressure field renews
// between two moonless intervals when the cloud relief is extinguished.

float nightMask(){
 return smoothstep(91.,99.,hour)*(1.-smoothstep(106.,111.,hour));
}
float morningTime(){return hour>103.?hour-120.:hour;}
vec3 lightSky(vec2 pos,float blur,out float gap){
 float alt=clamp((.65-pos.y)/.65,0.,1.);
 float t=mod(hour+17.,120.)-65.;
 float wind=t*.001;
 float extra=.016*(1.-exp(-holdWind/16.));
 t+=holdWind;

 vec2 st=vec2(pos.x*1.76,pos.y);
 // Inverse projection of the wind field. Cloud bases move more slowly at low elevations.
 vec2 p=(st-vec2(.76,.74))/(.65+.66*alt);
 vec2 gust=p-vec2(.0027*t,-.00047*t);
 float mass=flow(gust*4.7+vec2(.19,.35));
 float lift=flow(9.3*gust+vec2(.015*t,.71));
 float detail=flow(19.6*gust+vec2(1.47,.011*t));
 float swell=(mass-.5)*.56+(lift-.5)*.31+(detail-.5)*.13;
 float height=smoothstep(.105,.58,alt);
 vec2 q=pos;
 float spanX=smoothstep(0.,.275,pos.x)*(1.-smoothstep(.73,1.,pos.x));
 float shearSpeed=.046+.785*alt+1.02*height*spanX;
 q.x=.5+(pos.x-.5)*.879-(wind+extra*(.52+.48*spanX))*shearSpeed;
 q.y=.016+pos.y*.963;
 q.y-=.024*smoothstep(.43,.68,q.y);
 q.y-=height*(.029*swell+.007*(lift-.5)+.125*wind*alt);
 q.x+=height*(.009*(detail-.5)+.016*(lift-.5));
 // Cloud shoulders expand around small pockets of rising air.
 vec2 eddies=st-t*.001*vec2(2.57,-.22);
 float buoyancy=flow(eddies*vec2(13.,9.)+vec2(0.,t*.005));
 float cap=flow(eddies*vec2(31.,28.)+vec2(t*.014,0.));
 q.y+=height*(.010*(buoyancy-.5)+.003*(cap-.5));
 q=clamp(q,vec2(.001),vec2(.999,.632));
 float cut=0., rEdge=0., lEdge=0., ramp=0.;
 if(q.y>.539){
   float a=q.x*1920.;float mid=-999.;
   if(abs(a-203.)<65.)mid=203.;
   if(abs(a-440.)<65.)mid=440.;
   if(abs(a-1164.)<65.)mid=1164.;
   if(abs(a-1384.)<65.)mid=1384.;
   if(abs(a-1601.)<65.)mid=1601.;
   if(abs(a-1838.)<65.)mid=1838.;
   if(abs(a-906.)<65.&&q.y>.592)mid=906.;
   cut=(1.-smoothstep(39.,64.,abs(a-mid)))*smoothstep(mid==906.?.592:.539,mid==906.?.612:.568,q.y);
   lEdge=(mid-50.)/1920.;rEdge=(mid+50.)/1920.;ramp=smoothstep(-50.,50.,a-mid);
   blur+=1.45*smoothstep(.552,.644,q.y);
 }
 vec3 blue=textureLod(blueTex,q,blur).rgb;
 vec3 noon=textureLod(dayTex,q,blur).rgb;
 vec3 dusk=textureLod(duskTex,q,blur).rgb;
 vec3 first=textureLod(firstTex,q,blur).rgb;
 if(cut>.0){
   vec2 L=vec2(lEdge,q.y),R=vec2(rEdge,q.y);
   blue=mix(blue,mix(textureLod(blueTex,L,blur).rgb,textureLod(blueTex,R,blur).rgb,ramp),cut);
   noon=mix(noon,mix(textureLod(dayTex,L,blur).rgb,textureLod(dayTex,R,blur).rgb,ramp),cut);
   dusk=mix(dusk,mix(textureLod(duskTex,L,blur).rgb,textureLod(duskTex,R,blur).rgb,ramp),cut);
   first=mix(first,mix(textureLod(firstTex,L,blur).rgb,textureLod(firstTex,R,blur).rgb,ramp),cut);
 }

 // Cloud optical thickness combines the original painted light and a sheared, evolving air mass.
 float volume=textureLod(blueTex,q,3.66).r;
 float body=smoothstep(.003,.284,volume-.16-.157*q.y);
 float bright=smoothstep(.11,.337,blue.r-blue.g+.211);
 float fringe=body*(1.-body)*4.;
 float softness=height*(.64+.36*alt);
 float air=clamp(body+fringe*softness*swell*.61,0.,1.);
 float fadeNight=nightMask();
 gap=1.-.91*air;
 float litEdge=bright*body;
 float thickness=(.57*mass+.3*lift+.13*detail-.5);
 float sunPatch=height*(.57*body+.23*fringe)*(thickness+.23*(buoyancy-.5));
 float shear=softness*fringe*swell*.55;
 // Density is lost first on the thin leeward margins. Preserve the original
 // cloud shapes and rim light even as the blue gap underneath opens up.
 float vapor=(.53*mass+.24*buoyancy+.16*lift+.07*cap);
 float moisture=smoothstep(.24,.69,vapor);
 float feather=body*(1.-body)*2.8;
 float margin=smoothstep(.28,.88,alt)*feather;
 float clearing=margin*(1.-moisture)*.27;
 float sun=clamp(q.y*1.7,0.,1.);
 blue=mix(blue,mix(vec3(.15,.327,.63),vec3(.236,.417,.695),sun),clearing);
 noon=mix(noon,mix(vec3(.188,.774,.926),vec3(.62,.868,.953),sun),clearing*.82);
 dusk=mix(dusk,mix(vec3(.549,.372,.776),vec3(.795,.564,.795),sun),clearing*.78);
 first=mix(first,mix(vec3(.226,.414,.737),vec3(.488,.604,.847),sun),clearing);
 gap=mix(gap,1.,clearing);
 float cloudWhite=smoothstep(.48,.797,textureLod(dayTex,q,2.6).r-.144*q.y);
 gap*=1.-cloudWhite*height*.89;
 gap=mix(gap,.92,fadeNight);
 blue+=sunPatch*vec3(.089,.061,.074)+shear*vec3(.082,.052,.025);
 dusk+=sunPatch*vec3(.125,.082,.066)+shear*vec3(.078,.053,.019);
 first+=sunPatch*vec3(.127,.094,.066)+shear*vec3(.119,.057,.016);
 noon+=sunPatch*vec3(.125,.069,.039)+shear*vec3(.129,.056,.012);
 vec3 night=vec3(.016,.024,.079)+vec3(.064,.087,.156)*pow(1.-alt,3.4);
 night+=vec3(.076,.111,.198)*max(0.,blue.r-.24)*.69*(1.-fadeNight);
 night+=vec3(.027,.016,.033)*gauss((pos.x-.82)*3.)*(1.-alt);
 vec3 col=noon*w.x+dusk*w.y+first*w.z+blue*w.w+night*dark;
 col+=vec3(.055,.013,-.015)*w.y*max(.0,1.-alt);
 col+=vec3(.04,.028,.018)*smoothstep(.42,.67,pos.y)*(w.w+w.z)*.49;
 float lo=smoothstep(.535,.654,pos.y);
 vec3 rim=w.x*vec3(.85,.94,.968)+w.y*vec3(.896,.73,.76)+w.z*vec3(.849,.744,.831)+w.w*vec3(.626,.552,.746)+dark*vec3(.103,.136,.271);
 col=mix(col,rim,lo*(.39+.53*pos.x));
 col+=vec3(.067,.042,.014)*afterglow*gauss((pos.y-.61)/.114);

 // First light from the right, under the banks. Upper cloud edges catch
 // a little direct sun while their undersides still see cool skylight.
 float mt=morningTime();
 if(mt<17.&&mt> -14.){
   float east=gauss((pos.x-.773)/.405);
   float a=mt+(1.-alt)*(3.18+2.55*east)-2.42;
   float azure=smoothstep(-11.4,6.8,a);
   float lavender=smoothstep(-5.2,10.6,a);
   float daylight=smoothstep(1.45,17.,a);
   vec3 predawn=blue*vec3(.657,.782,.938)+vec3(.002,.019,.034);
   vec3 morning=first*vec3(.753,.898,.969)+vec3(.067,.034,.017);
   vec3 am=mix(night,predawn,azure);
   am=mix(am,morning,lavender);
   am=mix(am,noon,daylight);
   float rose=smoothstep(-11.5,.65,mt)*(1.-smoothstep(.65,12.,mt));
   float thin=gauss((alt-.015)/(.117+.11*lavender));
   float flash=rose*(.28+.72*east);
   am+=vec3(.254,.102,.027)*thin*flash;
   am+=vec3(.188,.063,.011)*litEdge*rose*(.46+.54*east);
   am-=vec3(.039,.033,.018)*body*(1.-bright)*rose;
   float enter=smoothstep(-14.,-10.,mt)*(1.-smoothstep(12.,17.,mt));
   col=mix(col,am,enter);
 }

 // Oblique light reaches the shoulders of a bank before the air under it.
 // The same cloud optical depths are used to dim the seaward side.
 float morningSide = 1.-smoothstep(12.,36.,mt);
 float lowSun = min(1.,afterglow+.68*w.z+.48*w.w+dawn);
 float incidence = mix(-1.,1.,morningSide);
 vec2 side=vec2(.008*incidence,-mix(.021,.009,lowSun));
 float closeSky=textureLod(blueTex,q+side,3.18).r;
 float distantSky=textureLod(blueTex,q+side*2.9,4.44).r;
 float head=textureLod(blueTex,q-vec2(0.,.008),2.4).r;
 float fine=textureLod(blueTex,q,1.45).r;
 float pathDepth=.37*closeSky+.63*distantSky;
 float rimSoft=smoothstep(.005,.19,.75*(volume-pathDepth)+.25*(fine-head));
 float rimLight=smoothstep(.0,.115,fine-.65*closeSky-.35*head);
 float crown=clamp(.72*rimSoft+.43*rimLight,0.,1.);
 float under=smoothstep(.005,.193,pathDepth-volume)*(.29+.71*air);
 float occlusion=height*under*(.55+.45*body);
 float transmission=.49+.51*smoothstep(.12,.82,.55*lift+.45*mass);
 float dayLight=1.-dark;
 float warm=clamp(afterglow*.62+.68*w.z+.28*w.w+dawn,0.,1.);
 vec3 sunlit=mix(vec3(.116,.078,.037),vec3(.157,.083,.041),warm);
 vec3 shadeTint=mix(vec3(.069,.046,.018),vec3(.071,.058,.04),warm);
 col+=dayLight*height*crown*sunlit*transmission*(.59+.32*lowSun);
 col-=dayLight*occlusion*shadeTint*(1.33-transmission*.62);
 // Some of the cool underside becomes visible as the local sun patch moves on.
 float coreShadow=height*air*(1.-litEdge)*smoothstep(.27,.80,.77*mass+.23*buoyancy);
 col-=dayLight*coreShadow*vec3(.031,.022,.009);
 return col;
}
float architecture(vec2 p,vec3 c){
 if(p.y<553.)return 0.;
 if(p.y>=647.)return 1.;
 float m=1.-smoothstep(.45,.642+.068*smoothstep(.06,.85,p.x/1672.),c.b);
 m=max(m,1.-smoothstep(.077,.168,c.b-c.g));
 if(p.x>1277.&&p.x<1341.&&p.y>601.)m=1.;
if(p.x>473.&&p.x<490.&&p.y>610.&&p.y<628.)m=max(m,1.-smoothstep(.04,.15,c.b-c.r));
 return m;
}
// A six-second red pulse, tied to the same loop as the reflected ripples.
float beacon(){
 float phase=mod(time+3.,6.)-3.;
 return 1.-smoothstep(.09,.83,abs(phase));
}
vec3 signalLight(vec2 p){
 vec2 d=p-vec2(667.35,568.4);
 float pulse=beacon();
 float r=length(d);
 float lens=1.-smoothstep(1.15,2.65,r);
 float halo=gauss(r/4.35);
 float core=gauss(r/.94);
 return vec3(1.,.16,.055)*(lens*(.12+.16*dark)+pulse*(.64*lens+.38*halo))
       +vec3(.86,.58,.30)*pulse*core;
}

vec3 clockFace(vec3 c,vec2 dial){
 if(length(dial)<4.7){
   float hr=mod(hour*.2+5.,24.);
   vec2 hand=vec2(sin(hr*tau),-cos(hr*tau));
   vec2 shortHand=vec2(sin(hr*tau/12.),-cos(hr*tau/12.));
   float line=min(length(dial-hand*clamp(dot(dial,hand),0.,3.72)),length(dial-shortHand*clamp(dot(dial,shortHand),0.,2.52)));
   vec3 face=mix(vec3(.792,.756,.712),vec3(.204,.174,.162),dark);
   c=mix(c,mix(face,vec3(.054,.054,.091),1.-smoothstep(.23,.86,line)),1.-smoothstep(3.9,4.7,length(dial)));
 }
 return c;
}
// Coordinates are world pixels from the middle of the deck. The two
// transparent elevations include their own margins. Register the ironwork
// to the four existing feet and the hut to its sill and chimney.
vec3 closeStation(vec2 uv,vec3 sky){
 vec2 world=(uv-vec2(.5,647./941.))*vec2(3584.,2016.);
 // Clamp the last sample to the column feet, including the guard row
 // between the 32-pixel elevation and the 16-pixel deck.
 world.y=min(world.y,-1.35);
 bool cabin=world.x>0.;
 vec2 coords=cabin ? vec2(89.+(world.x-896.)*5.98,1134.+world.y*6.28)/vec2(1347.,1168.)
                   : vec2(169.+(world.x+1244.5)*4.,704.+world.y*4.31)/vec2(2182.,721.);
 if(any(lessThan(coords,vec2(0.)))||any(greaterThan(coords,vec2(1.))))return sky;
 vec4 texel=cabin ? textureLod(cabinTex,coords,1.52) : textureLod(canopyTex,coords,.95);
 if(texel.a<.025)return sky;
 vec3 pigment=texel.rgb;
 float lit=w.x+.59*w.y+.51*w.z+.32*w.w;
 float shadow=shade(vec2(uv.x,.58));
 vec3 place=pigment*(cabin?vec3(.78,.77,.84):vec3(.64,.67,.76));
 if(cabin){
   // Re-use the station plate's weathered siding for the broad colour
   // and shadows. Take only small relief from the new plank joints.
   vec2 px=coords*vec2(1347.,1168.);
   float wall=smoothstep(359.,387.,px.x)*(1.-smoothstep(1164.,1198.,px.x))
             *smoothstep(524.,566.,px.y)*(1.-smoothstep(1074.,1114.,px.y));
   vec2 frame=abs(px-vec2(899.,704.));
   wall*=max(smoothstep(129.,145.,frame.x),smoothstep(152.,165.,frame.y));
   if(wall>0.){
     vec2 original=clamp(uv*resolution-.5,vec2(1282.,602.),vec2(1336.,643.));
     // Sample unbroken boards around the old door and lit window.
     if(original.y<629.)original.x=original.x<1322.?clamp(original.x,1300.,1304.):max(original.x,1329.);
     else original.x=max(original.x,1291.);
     vec3 wood=textureLod(photo,(original+.5)/resolution,0.).rgb;
     vec3 relief=pigment-textureLod(cabinTex,coords,4.).rgb;
     vec3 siding=wood+.34*relief;
     float door=(1.-smoothstep(575.,607.,px.x))*(1.-smoothstep(942.,983.,px.y));
     siding=mix(siding,mix(place,wood,.45)+.18*relief,door);
     place=mix(place,siding,.91*wall);
   }
 }
 place*= (1.+.44*w.x+.08*w.z+.13*w.y)*(1.-.29*shadow*lit);
 place+=w.x*vec3(.045,.069,.076)+w.y*vec3(.046,.016,.008);
 place=mix(place,place*.16+vec3(.009,.013,.029),dark);
 if(cabin){
   // Only window glass emits light. Keep reflected amber on the timber
   // subdued, even where the trim has the same hue as the lit panes.
   vec2 pane=abs(coords*vec2(1347.,1168.)-vec2(899.,702.));
   float glass=(1.-smoothstep(92.,98.,pane.x))*(1.-smoothstep(111.,117.,pane.y));
   float amber=glass*smoothstep(.1,.42,pigment.r-pigment.b)*smoothstep(.42,.9,pigment.r);
   vec3 lamp=pigment*vec3(1.,.91,.83);
   place=mix(place,lamp,amber);
   place+=vec3(1.,.46,.12)*(.043+.17*dark+.05*w.w)*flare(world,vec2(1031.,-68.),vec2(36.,35.));
 }else{
   // The canopy borrows the sky colour through the glass only.
   float glass=smoothstep(.32,.71,pigment.r)*(1.-smoothstep(.30,.33,coords.y));
   place=mix(place,sky*(.74+.28*pigment.b),.7*glass);
   vec2 dial=(coords*vec2(2182.,721.)-vec2(1918.,423.))*.112;
   place=clockFace(place,dial);
 }
 return mix(sky,place,smoothstep(.015,.985,texel.a));
}

// The station painting owns the silhouette, including the uneven brackets
// and rungs. Read fine surface detail only where the painted iron covers it.
vec3 closeLight(vec2 p,vec3 original,float coverage,vec3 sky){
 bool semaphore=p.x>650.&&p.x<710.;
 float lampX=p.x<300.?95.7:(p.x<1100.?598.4:1502.2);
 float y=min(p.y,646.18);
 vec2 px;
 if(semaphore){
   // Align the lens, arm and railing separately. Below the platform
   // retain the original asymmetric ladder rather than a second set of bars.
   float dx=p.x-667.35;
   float arm=smoothstep(572.,576.,y)*(1.-smoothstep(582.,586.,y));
   px.x=348.+19.65*dx-arm*5.75*max(dx-5.,0.);
   px.y=y<573.?140.+(y-568.4)*25.:
        y<584.?327.+(y-579.)*18.:
        y<602.?577.+(y-591.5)*19.:
               780.+(y-602.)*26.2;
 }else{
   // The original lantern has a deep hood, short shaft and broad foot.
   float shaft=smoothstep(596.,601.,y);
   px.x=362.+mix(21.1,16.8,shaft)*(p.x-lampX);
   px.y=y<600.?192.+(y-587.85)*24.7:
        y<628.?492.+(y-600.)*43.8:1718.+(y-628.)*23.5;
 }
 vec2 q=px/(semaphore?vec2(803.,1958.):vec2(724.,2172.));
 if(any(lessThan(q,vec2(0.)))||any(greaterThan(q,vec2(1.))))return original;
 vec4 art=semaphore?textureLod(signalTex,q,2.55):textureLod(lampTex,q,2.94);
 float enamel=semaphore?smoothstep(.12,.32,art.r-art.b):0.;
 vec3 iron=art.rgb*mix(vec3(.46,.49,.65),vec3(.81,.62,.69),enamel);
 iron*=1.+.3*w.x+.08*w.y;
 iron=mix(iron,iron*.15+vec3(.009,.013,.029),dark);
 float weight=semaphore?mix(.22,.66,1.-smoothstep(582.,593.,y)):.58;
 vec3 c=mix(original,iron,weight*art.a*coverage);
 if(!semaphore){
   float lamps=smoothstep(.04,.78,dark);
   vec2 bulb=p-vec2(lampX,591.5);
   float pane=smoothstep(185.,214.,px.y)*(1.-smoothstep(359.,383.,px.y));
   float glass=smoothstep(.34,.7,art.b);
   vec3 light=mix(sky,vec3(.95,.61,.29)*(.51+.49*gauss(length(bulb)/3.6)),lamps);
   c=mix(c,mix(iron,light,glass),.84*pane*art.a);
   float glow=flare(bulb,vec2(0.),vec2(1.4,1.97))+.18*gauss(length(bulb)/5.9);
   c+=vec3(.81,.53,.22)*glow*lamps;
 }
 return mix(original,c,detailMix);
}

vec3 skyAndStation(vec2 uv,vec3 still,vec3 old){
 vec2 p=uv*resolution-.5;float y=p.y;
 float gap;
 vec3 sky=lightSky(uv,.06,gap);
 if(starsOn>0.)sky+=starField(uv,gap+.055*dark);
 if(p.x>1210.&&p.x<1340.&&p.y<567.&&p.y>482.){
   vec2 drift=vec2(1326.-p.x,566.-p.y);
   float f=time*tau/18.;
   float dist=drift.y;
   float soot=flow(vec2(drift.x*.057+.67*cos(f),dist*.071+sin(f*2.)));
   float path=.55*dist+.014*dist*dist+(.25+.14*dist)*sin(.17*dist-3.*f);
   float plume=gauss((drift.x-path)/(1.78+.28*dist))*(1.-smoothstep(3.,60.,dist))*smoothstep(-.5,3.,dist);
   sky=mix(sky,vec3(.85,.824,.872),plume*(.08+.23*soot)*(w.y+w.z+.28*w.w+dawn*.77));
 }
 if(y<553.)return sky;
 float m=architecture(p,still);
 float lit=w.x+.59*w.y+.51*w.z+.32*w.w;
 if(y>609.&&y<647.){
   float h=clamp((y-613.)/34.,0.,1.);
   vec3 sea=old;
   vec3 detail=sea-vec3(.21,.327,.565);
   vec3 farSea=vec3(.134,.309,.519)+vec3(.36,.376,.358)*exp(-h*1.28);
   vec3 daySea=farSea+detail*vec3(.67,.75,.65)+vec3(.119,.091,.094);
   vec3 pinkSea=vec3(.484,.337,.495)+vec3(.20,.19,.18)*exp(-h*2.)+detail*.77;
   vec3 firstSea=vec3(.368,.388,.584)+detail*.88+vec3(.11,.078,.063)*exp(-h*3.);
   vec3 nightSea=mix(vec3(.044,.075,.170),vec3(.12,.141,.279),exp(-h*2.7))+detail*.114;
   vec3 off=w.x*daySea+w.y*pinkSea+w.z*firstSea+w.w*sea+dark*nightSea;
   off+=dawn*gauss((uv.x-.773)/.395)*vec3(.129,.055,.011)*exp(-h*1.7);
   off*=1.-shade(vec2(uv.x,.58*h))*(.195*w.x+.123*w.y+.076*w.z+.046*w.w);
   sky=mix(sky,off,smoothstep(611.9,614.,y));
 }
 if(repaint)return closeStation(uv,sky);
 bool light=lightStrip && paintedLights>0.;
 if(!atlas||(m<.001&&!light))return sky;
 float shadow=shade(vec2(uv.x,.58));
 vec3 place=still*(1.+.47*w.x+.07*w.z+.16*w.y)*(1.-.31*shadow*lit);
 place+=w.x*vec3(.045,.069,.076)+w.y*vec3(.055,.018,.009);
 place=mix(place,still*.124+vec3(.009,.013,.029),dark);
 float amber=smoothstep(.059,.37,still.r-still.b)*smoothstep(.28,.84,still.r);
 if(p.x>1305.&&p.x<1327.&&y>602.&&y<626.){
   place=mix(place,vec3(.965,.637,.224),amber*(.78+.13*dark));
 }
 float roof=(1.-smoothstep(.0,1.,abs(y-590.)/13.))*step(244.,p.x)*step(p.x,480.);
 place+=roof*vec3(.22,.175,.116)*gauss((p.x-260.-(hour-32.)*23.)/46.)*smoothstep(.205,.4,still.b);
 if(y>581. && y<598. && p.x>247.+1.9*(597.-y) && p.x<485.-1.9*(597.-y)){
   sky=mix(sky,still*(1.-.91*dark)+vec3(.12,.15,.14)*w.x, .37);
   sky+=vec3(.26,.193,.11)*gauss((p.x-247.-(hour-32.)*33.)/35.)*(1.-m);
 }
 vec3 c=mix(sky,place,m);
 c+=vec3(1.,.48,.124)*(.047+.19*dark+.056*w.w)*flare(p,vec2(1316.,614.),vec2(19.,16.));
 float lamps=smoothstep(.04,.78,dark);
 float bulbs=0.;
 for(int i=0;i<3;i++){
   float x=i==0?96.:(i==1?599.:1502.);
   bulbs+=flare(p,vec2(x,588.),vec2(2.1,2.7))+.08*flare(p,vec2(x,588.),vec2(9.));
 }
 vec2 dial=p-vec2(460.3,619.);
 c=clockFace(c,dial);
 vec3 glow=lamps*bulbs*vec3(.635,.406,.201);
 if(light)return closeLight(p,c,m,sky)+glow*(1.-detailMix)*m;
 c+=glow;
 return c;
}
// Soft wind-driven offshore swells, fading in the haze towards the horizon.
uniform float span;
vec3 openWater(vec2 px,vec3 still,float t){
 float x=px.x,y=px.y,u=(x+.5)/resolution.x;
 float distancePx=y-(647.-span);
 if(distancePx < -8.)return still;
 float east=smoothstep(.02,.79,u);
 float blue=mix(.672,.743,east);
 float station=smoothstep(blue-.145,blue-.023,still.b)*smoothstep(.09,.168,still.b-still.g);
 float outer=smoothstep(.35,.569,still.b)*smoothstep(.117,.212,still.b-still.g);
 float clear=mix(station,outer,smoothstep(625.,630.,y));
 if(x>1277.&&x<1341.&&y>601.)clear=0.;
 if(repaint||(!atlas && architecture(px,still)>.01))clear=1.;
 if(clear<=.001)return still;
 float h=clamp(distancePx/span,0.,1.);
 float z=1./(.51+h);
 vec2 p=vec2((u-.5)*2.*z,z);
 // Distant banks of wind, with smaller crests breaking up the sky reflection.
 float gust=flow(p*vec2(16.7,8.1)+vec2(.55*cos(t),.42*sin(t)));
 float fleck=flow(p*vec2(60.,32.)+vec2(.76*sin(2.*t),.53*cos(2.*t)));
 float ridge=sin(dot(p,vec2(21.,-37.))-3.*t+3.7*gust+1.27*fleck);
 float wave=sin(dot(p,vec2(-24.6,-71.))-4.*t+4.2*gust+2.46*fleck+.53*ridge);
 float cap=sin(dot(p,vec2(38.,-119.))-5.*t+5.1*gust+2.3*fleck+.81*wave);
 float slope=.64*ridge+.54*wave*smoothstep(.07,.37,h)+.3*cap*smoothstep(.41,.8,h);
 vec3 horizonColor=mix(vec3(.314,.395,.643),vec3(.451,.455,.687),east);
 vec3 body=mix(vec3(.172,.287,.529),vec3(.233,.352,.593),east);
 float sky=exp(-h*3.7);
 vec3 sea=mix(body,horizonColor,sky);
 float light=smoothstep(.32,1.23,slope+.21*fleck);
 float glints=smoothstep(.53,.78,.4*gust+.6*fleck)*light*light;
 float chop=flow(p*vec2(178.,58.)+vec2(sin(2.*t),cos(3.*t)));
 float foam=smoothstep(.42,.77,.31*chop+.39*fleck+.30*gust)*smoothstep(.85,1.28,slope);
 float roughness=flow(p*vec2(330.,114.)+vec2(.56*sin(4.*t),.5*cos(4.*t)));
 float wake=smoothstep(.38,.71,.41*chop+.35*roughness+.24*fleck)*smoothstep(.31,1.03,slope);
 float breezeArea=flow(vec2(6.*u+.16*cos(t),2.1*h+.21*sin(t)));
 float fold=(.039*slope+.023*(gust-.5)+.032*(fleck-.5)+.023*(chop-.5))+(.071*glints+.142*foam+.113*wake)*(.41+.69*smoothstep(.12,.86,breezeArea));
 sea+=(breezeArea-.5)*vec3(.034,.047,.052)*smoothstep(.0,.6,h);
 sea+=smoothstep(.03,.39,h)*fold*vec3(.92,.95,1.);
 sea+=vec3(.038,.022,.017)*exp(-h*1.4)*gauss((u-.73)*3.);
 vec3 haze=still+vec3(.029,.025,.022)*gauss((distancePx+.9)/4.);
 vec3 horizonSea=mix(haze,sea,smoothstep(-1.12,1.04,distancePx));
 return mix(still,horizonSea,clear*(1.-smoothstep(646.,647.,y)));
}

// Local wave packets meeting the wall. The residue lingers where the crest broke.
vec2 washAt(float x,float sec,float center,float when,float radius,float drift){
 float a=(x-center)/radius;
 float age=mod(sec-when-drift*a-.12*sin(3.3*a)+9.,18.)-9.;
 float spread=.68+.36*smoothstep(-.7,1.1,age);
 float reach=gauss(a/spread);
 float hit=gauss(age/(.69+.45*smoothstep(-.4,.6,age)));
 float tail=gauss((age-1.09)/1.16);
 return reach*vec2(hit,tail);
}
vec3 breeze(vec2 uv,vec3 still){
 vec2 px=uv*resolution-.5;
 float x=px.x,y=px.y;
 if(span>0.&&y<647.)return openWater(px,still,tau*fract(time/18.));
 if(y<627.5)return still;
 float t=tau*fract(time/18.);
 float u=uv.x;
 if(y<647.){
   float h=(y-627.5)/19.5;
   float mask=smoothstep(.24,.355,still.g)*smoothstep(.074,.194,still.b-still.r);
   mask*=smoothstep(.0,.12,h)*(1.-smoothstep(.865,.985,h));
   float q=sin(24.*u+t)*.55+sin(u*42.-t)*.31;
   float v=sqrt(h+.008);
   float w=cos(29.*v+12.*u-3.*t+q)+.63*sin(49.*v-22.*u-4.*t+.3*q);
   float glimmer=pow(max(0.,w*.63),4.)*flow(vec2(x*.019+cos(t),v*6.+sin(t)));
   vec3 sea=still+vec3(-.052,-.023,.002)+.025*w*vec3(.83,.93,1.)+.155*glimmer*vec3(.80,.79,.91);
   return mix(still,sea,mask);
 }
 float d=y-657.;
 if(d< -3.)return still;
 vec2 foam=vec2(0.);
 if(d<65.){
   foam=washAt(x,mod(time,18.),1324.,.35,107.,-.35)*.75
       +washAt(x,mod(time,18.),440.,3.35,144.,.47)
       +washAt(x,mod(time,18.),587.,4.09,69.,.23)*.54
       +washAt(x,mod(time,18.),942.,7.8,133.,.32)*.83
       +washAt(x,mod(time,18.),91.,9.0,95.,-.24)*.48
       +washAt(x,mod(time,18.),1520.,12.06,157.,-.41)*.88
       +washAt(x,mod(time,18.),698.,14.91,127.,.46)*.69;
 }
 foam*=1.-smoothstep(30.,65.,d);
 float wash=foam.x,tail=foam.y;
 float v=max(0.,d/284.);
 float z=1./(.203+v);
 vec2 pos=vec2((u-.5)*1.78*z,z);
 vec2 flowPos=pos*vec2(2.9,2.6);
 float bend=flow(flowPos+vec2(.37*cos(t),.41*sin(t)))-.5;
 float rip=flow(flowPos*vec2(2.5,4.)+vec2(.62*sin(2.*t),.76*cos(2.*t)))-.5;
 pos.y+=.094*bend+.035*rip;
 float swell=sin(dot(pos,vec2(2.8,-7.45))-2.*t+.4)
             +.62*sin(dot(pos,vec2(-2.1,-12.65))-3.*t+1.5)
             +.34*sin(dot(pos,vec2(6.7,-16.3))-3.*t+3.7);
 float wind=sin(dot(pos,vec2(8.22,-22.6))-4.*t+.64*swell)
            +.69*sin(dot(pos,vec2(-5.7,-28.1))-4.*t+.53*swell+4.1)
            +.44*sin(dot(pos,vec2(15.9,-36.5))-5.*t+1.07*swell+.6)
            +.28*sin(dot(pos,vec2(-9.8,-48.5))-6.*t+1.37*swell+2.9);
 float scatter=flow(pos*vec2(11.7,19.4)+vec2(.45*cos(t),.46*sin(t)));
 float gust=flow(pos*vec2(3.8,4.6)+vec2(.36*sin(t),.39*cos(t)));
 float slope=.49*swell+.41*wind;
 float nearWall=exp(-v*5.6);
 float a=sin(.71*d+.067*x-5.*t+wind*.54)+.56*sin(1.21*d-.074*x-7.*t+.78*swell);
 float drift=(.29+.48*gust+.28*scatter);
 float vertical=((5.1+v*4.)*drift*slope+nearWall*(a*1.72+3.7*(wash+tail)*sin(.43*d-6.*t)))*smoothstep(0.,7.,d);
 float horizontal=(wind*.76+a*.96+swell*.5)*nearWall+v*.69*slope;
 vec2 delta=vec2(horizontal,vertical)/resolution;
 surfaceMove=delta;
 vec3 reflection=textureLod(photo,uv+delta,.0).rgb;
 vec3 outCol=mix(still,reflection,.94*smoothstep(0.,5.,d));
 float fade=smoothstep(0.,.046,v);
 float mid=fade*(1.-smoothstep(.23,.7,v));
 vec3 light=vec3(.81,.85,1.);
 outCol+=fade*mix(vec3(-.034,-.009,.011),vec3(-.006,.002,.005),v);
 outCol+=light*drift*(slope*.042+.033*(scatter-.5))*fade*(1.-.61*v);
 float sky=smoothstep(.48,1.48,.66*wind+.27*swell+.49*(scatter-.5));
 outCol+=light*mid*(.018+.125*smoothstep(.33,.82,scatter*.64+gust*.36))*sky;
 if(d<19.){
   float curl=.51*sin(x*.115-3.*t)+.31*sin(.24*x+5.*t)+.19*sin(.416*x-6.*t);
   float lip=d-(2.57-2.78*wash+1.8*tail+.65*curl+.38*swell);
   float roll=flow(vec2(x*.036+.31*cos(t*2.),lip*.28+sin(t*3.)));
   float fray=flow(vec2(x*.185+.54*sin(t*3.),lip*.52+.44*cos(4.*t)));
   float grain=flow(vec2(x*.49+.4*cos(t*4.),lip*.88+sin(t*5.)));
   float rim=gauss((lip-.65*roll)/(.89+.82*roll));
   float lace=.43*roll+.41*fray+.16*grain;
   float bubble=gauss((lip-.96-1.42*roll)/2.67)*smoothstep(.47,.72,lace);
   float crest=1.14*rim*smoothstep(.16,.89,wash)*(.18+.55*lace);
   float residue=(wash*.41+tail*.22)*bubble;
   outCol=mix(outCol,vec3(.79,.83,.94),clamp(crest+residue,0.,.64));
 }
 return outCol;
}


// In world pixels relative to the deck. The jambs sit under the original
// eaves; the sill, roof, chimney and stairs stay in place as the wall fades.
vec3 roomImage(vec2 uv,vec3 outside,bool water){
 vec2 world=(uv-vec2(.5,647./941.))*vec2(3584.,2016.);
 vec2 q=(world-vec2(944.,-96.))/vec2(136.,84.);
 if(any(lessThan(q,vec2(0.)))||any(greaterThan(q,vec2(1.))))return outside;
 vec3 room=textureLod(roomTex,q,water?4.6:1.65).rgb;
 // Skylight fills the timber shadows while the brass lamp keeps its amber pool.
 float lamp=1.-smoothstep(.10,.49,length((q-vec2(.49,.39))*vec2(1.32,.86)));
 float wood=smoothstep(.015,.16,room.r-room.b);
 float shade=wood*(1.-.82*lamp)*(1.-smoothstep(.40,.84,room.r));
 vec3 ambient=mix(vec3(.46,.58,.75),vec3(.53,.49,.71),w.z+w.w);
 ambient=mix(ambient,vec3(.14,.18,.36),dark);
 room=mix(room,ambient,shade*(.21+.06*dark));
 room*=1.-shade*(.08+.18*dark);
 room+=vec3(.042,.027,.009)*lamp*lamp*wood;
 if(q.x>.45&&q.x<.68&&q.y>.258&&q.y<.516){
   float pane=smoothstep(.01,.085,room.b-room.r);
   vec3 seaTint=mix(vec3(.54,.68,.94),vec3(.12,.17,.34),dark);
   room=mix(room,mix(room,room*seaTint,.48*w.w+.95*dark)+vec3(.1,.14,.13)*w.x,pane);
 }
 if(water){
   room=room*vec3(.73,.67,.68)+vec3(.04,.075,.16)*(1.-dark);
   room=mix(outside,room,.56);
 }
 return mix(outside,room,smoothstep(0.,1.,opening));
}

vec3 seaLight(vec2 uv,vec3 old){
 vec2 p=uv*resolution-.5;
 float v=(p.y-657.)/284.;
 vec2 du=surfaceMove;
 vec2 ray=vec2(uv.x,1.395-uv.y-.046*smoothstep(.12,.9,v))+vec2(du.x,-du.y)*1.63;
 float gap;
 vec3 sky=lightSky(ray,1.62,gap);
 vec3 original=textureLod(photo,uv+du,3.).rgb;
 float depth=smoothstep(.02,1.,v);
 float shadow=shade(vec2(uv.x,.59+1.22*v));
 float damp=1.-shadow*(.175*w.x+.126*w.y+.070*w.z+.047*w.w);
 vec3 water=sky*mix(vec3(.86,.897,.964),vec3(.48,.60,.80),depth);
 water+=mix(vec3(.007,.018,.025),vec3(.017,.087,.134),depth)*w.x;
 water*=1.-.14*w.y*depth;water*=1.-w.w*vec3(.22,.151,.122)*(.29+.71*depth);water+=vec3(.105,.008,-.047)*w.y;
 float colorShift=1.-w.w*mix(.62,.19,smoothstep(.1,.49,v));
 float loss=max(.0,original.b-old.b);
 float high=max(.0,old.b-original.b);
 float silhouette=smoothstep(.019,.208,loss);
 vec3 surface=water+(old-original)*vec3(.79,.86,.93);
 surface=mix(surface,surface*vec3(.33,.358,.48),silhouette*.81);
 surface=mix(surface,old,.079+.391*(1.-smoothstep(.0,.386,v)));
 surface=mix(old,surface,colorShift);
 surface*=damp;
 vec3 blackWater=mix(vec3(.049,.073,.151),vec3(.008,.017,.047),smoothstep(.0,.9,v))+.13*old*vec3(.46,.55,.81);
 blackWater+=.115*(old-original)+.17*high;
 blackWater*=1.-.74*silhouette;
 surface=mix(surface,blackWater,clamp(dark+.44*dawn*dark*(1.-dark),0.,1.));

 // The window reflection is broken into short horizontal flecks by
 // the local surface slope and stretched towards the viewer.
 float gold=smoothstep(.018,.285,old.r-old.b)*smoothstep(.25,.73,old.r);
 float wavePhase=tau*time/18.;
 float localY=p.y-688.;
 float broke=sin(.86*localY-3.*wavePhase+.56*sin(.39*localY+2.*wavePhase));
 float brokenLight=sin(.48*localY+2.*wavePhase-.39*du.y*941.+.075*(p.x-1316.));
 float gleam=smoothstep(.3,1.27,.72*brokenLight+.55*broke+.27*sin(localY*1.51+5.*wavePhase));
 vec2 lightUV=p+du*resolution;
 float beamX=lightUV.x-1316.+broke*1.98;
 float falloff=gauss((localY-4.)/25.)*smoothstep(-29.,-12.,localY);
 float brush=gauss(beamX/(6.2+3.3*broke+2.8*brokenLight))*falloff;
 float pool=flare(lightUV,vec2(1316.,689.),vec2(16.,21.));
 float nightLight=.18+.58*dark+.19*w.w+.083*w.z;
 surface=mix(surface,vec3(.96,.569,.21),gold*(.47+.11*w.w+.118*dark)*(.88+.19*brokenLight+.12*broke));
 surface+=vec3(1.,.49,.126)*nightLight*(pool*(.084+.061*brokenLight)+brush*(.09+.52*gleam));

 if(seaOn>.001||starsOn>.001){
   float vis=smoothstep(.015,.294,v);
   vec2 shifted=p+du*resolution*.48;
   vec3 reflected=starField(ray,gap)*.71;
   float drift=time*tau/18.;
   float veil=flow(vec2(uv.x*6.2,v*2.1)+.11*vec2(cos(drift),sin(drift)));
   float stage=seaOn-dawn*.24*gauss((uv.x-.8)/.33);
   float gems=stars(shifted,27.,9.,stage)*1.06+stars(p+du*resolution*.24,17.,108.,stage)*.48;
   gems*=.42+.62*veil;
   float show=(.69+.65*depth)*(.54+.46*seaOn);
   surface+=vis*(reflected+show*vec3(.63,.795,1.09)*gems);
 }
 if(dark>.04&&p.y<753.){
   vec2 label=p+du*resolution*.79;
   float pools=0.;
   for(int i=0;i<3;i++){
     float x=i==0?96.:(i==1?599.:1502.);
     pools+=flare(label,vec2(x,723.),vec2(2.4,5.9));
   }
   surface+=vec3(.344,.203,.079)*dark*pools*(.75+.24*sin(label.y*1.86));
 }
 // Break the returning light into flecks on the existing swell.
 if(abs(p.x-667.35)<16. && abs(p.y-735.)<25.){
   vec2 d=lightUV-vec2(667.35,735.6);
   d.x+=1.25*sin(.76*d.y-3.*wavePhase);
   float fleck=.23+.77*smoothstep(-.55,.86,sin(1.06*d.y-4.*wavePhase+.21*d.x));
   float reflected=flare(d,vec2(0.),vec2(3.45,6.82))*fleck;
   surface+=vec3(1.,.19,.075)*reflected*(.048*dark+(.34+.16*dark)*beacon());
 }
 if(pass>0.&&p.y<752.){
   float run=(trainTime-94.)/22.;
   vec2 coord=vec2((p.x+du.x*1330.-mix(-1010.,1460.,run)) / 1.02,649.+(p.y-659.+du.y*384.)/1.05);
   vec4 tr=textureLod(trainTex,coord/resolution,.6);
   surface=mix(surface,tr.rgb*vec3(.985,.94,.858),tr.a*pass*.91*smoothstep(657.,663.,p.y));
 }
 if(opening>0. && p.x>1264. && p.x<1352. && p.y<724.){
   vec2 reflected=vec2(uv.x,1304./941.-uv.y)+du*vec2(1.15,-.94);
   surface=roomImage(reflected,surface,true);
 }
 return surface;
}

// Reconstruct edges in the station plate once at the native tile scale.
// Bound the cubic lobes by the local colour range to protect the lit panes.
vec4 cubic(float f){
 float f2=f*f, f3=f2*f;
 return vec4(-.75*(f3-2.*f2+f),1.+1.25*f3-2.25*f2,
             .75*f+1.5*f2-1.25*f3,.75*(f3-f2));
}
// Smooth reference over the same 4x4 neighbourhood. Unlike a box average,
// these weights vary continuously as the sample crosses a source pixel.
vec4 spline(float f){
 float g=1.-f;
 return vec4(g*g*g,4.-6.*f*f+3.*f*f*f,4.-6.*g*g+3.*g*g*g,f*f*f)/6.;
}
vec3 stationSample(vec2 uv,bool closeUp){
 ivec2 size=textureSize(photo,0);
 vec2 p=uv*vec2(size)-.5;
 vec4 wx=cubic(fract(p.x)), wy=cubic(fract(p.y));
 vec4 sx=spline(fract(p.x)), sy=spline(fract(p.y));
 ivec2 base=ivec2(floor(p))-1;
 vec3 sum=vec3(0.), lo=vec3(1.), hi=vec3(0.), average=vec3(0.);
 for(int j=0;j<4;j++)for(int i=0;i<4;i++){
   vec3 c=texelFetch(photo,clamp(base+ivec2(i,j),ivec2(0),size-1),0).rgb;
   sum+=c*wx[i]*wy[j];
   if(i>=1&&i<=2&&j>=1&&j<=2){
     lo=min(lo,c);
     hi=max(hi,c);
   }
   average+=c*(closeUp?sx[i]*sy[j]:1./16.);
 }
 if(closeUp){
   // Preserve the glass transmission. Dark struts and the cabin can
   // take more contrast than the bright sky visible through the roof.
   float glass=1.-smoothstep(.28,.49,sum.b);
   float gain=uv.x<.5 ? mix(.08,.94,glass) : 1.18;
   float delta=dot(sum-average,vec3(.25,.65,.10));
   float light=delta*gain/(1.+abs(delta)*9.);
   return clamp(sum+light,lo-.022,hi+.022);
 }
 vec3 detail=clamp((sum-average)*.32,vec3(-.046),vec3(.046));
 return clamp(sum+detail,lo-.014,hi+.014);
}

void main(){
 // Duplicate the adjacent sky and sea rows on each side of the atlas boundary.
 atlas=gl_FragCoord.y>=atlasStart-1.;
 vec2 uv=gl_FragCoord.xy/viewport;
 bool closeUp=gl_FragCoord.y>=closeStrip.x-1.;
 lightStrip=false;
 if(closeUp){
   float column=gl_FragCoord.x/32.;
   uv.x=(column+(column<closeStrip.y?closeStrip.z:closeStrip.w))/224.;
   uv.y=(600.+.25*(gl_FragCoord.y-closeStrip.x))/viewport.y;
 }else if(atlas){
   float side=step(atlasStart+stripHeight-1.,gl_FragCoord.y);
   float line=gl_FragCoord.y-atlasStart-side*stripHeight;
   float column=gl_FragCoord.x/32.;
   // The upper and lower six tiles fit in the space above the deck
   // vacated by the close-up canopy. Leave a gutter between lights.
   lightStrip=detailMix>0. && column<26. && line<192.;
   if(lightStrip){
     float offset=column<6.?lightOffsets.x:column<12.?lightOffsets.y:
                  column<18.?lightOffsets.z:lightOffsets.w;
     uv.x=(column+offset)/224.;
     uv.y=(600.+.25*(line+mix(1.,192.,side)))/viewport.y;
     closeUp=true;
   }else{
     uv.x=.5*(uv.x+side);
     uv.y=(600.+.5*line)/viewport.y;
   }
 }
 uv.y+=647./941.-87./126.;
 // Retain the wide painting down to the last pixel. During the short
 // zoom transition blend two complete elevations, never two alpha masks.
 bool detailed=closeUp && !lightStrip && painted>0. && uv.y<648./941.;
 repaint=false;
 vec3 base=vec3(0.);
 if(!detailed||detailMix<1.){
   vec3 still=atlas ? stationSample(uv,closeUp) : textureLod(photo,uv,0.).rgb;
   base=breeze(uv,still);
   if(uv.y*resolution.y<657.)base=skyAndStation(uv,still,base);
 }
 if(uv.y*resolution.y<657.){
   if(detailed){
     repaint=true;
     vec3 clean=vec3(.314,.395,.643);
     vec3 fine=skyAndStation(uv,clean,breeze(uv,clean));
     base=mix(base,fine,detailMix);
   }
   if(atlas&&abs(uv.x*resolution.x-668.)<10. && uv.y*resolution.y<581.)
     base+=signalLight(uv*resolution-.5);
   if(atlas&&opening>0.)base=roomImage(uv,base,false);
   frag=vec4(base,1.);
   return;
 }
 float s=time/7.6;
 float fade=smoothstep(.0,.23,s)*(1.-smoothstep(.69,1.,s));
 if(uv.y<.704 || fade<=0. || strength==0.){frag=vec4(seaLight(uv,base),1.);return;}
 float z=eye/(uv.y-horizon);
 vec2 p=vec2((uv.x-.5)*aspect*z,z);
 float crest=(s-.50)*1.96;
 vec2 rel=p-vec2(.01,1.765);
 if(abs(dot(rel,along))>1.35||abs(dot(rel,travel)-crest)>.57){frag=vec4(seaLight(uv,base),1.);return;}
 float h=level(p,s,crest);
 p*=1.-h/eye;
 vec2 e=vec2(.003,0.);
 vec2 slopes=vec2(level(p+e.xy,s,crest)-level(p-e.xy,s,crest),
                  level(p+e.yx,s,crest)-level(p-e.yx,s,crest))/(2.*e.x);
 vec3 normal=normalize(vec3(-slopes.x,1.,-slopes.y));
 vec3 view=normalize(vec3(p.x,h-eye,p.y));
 vec3 ray=reflect(view,normal);
 vec3 flatRay=vec3(view.x,-view.y,view.z);
 float delta=dot(slopes,travel);
 // Perturbed sky radiance and Fresnel response of the sloping surface.
 float F=.02+.98*pow(1.-clamp(-dot(view,normal),.001,1.),5.);
 float F0=.02+.98*pow(1.+view.y,5.);
 vec3 deep=vec3(.075,.14,.315);
 vec3 light=skyRay(ray);
 vec3 diffuse=skyRay(flatRay);
 vec3 response=(light-diffuse)*.63+(F-F0)*(diffuse-deep)*.62;
 float face=smoothstep(.009,.039,delta);
 float opposition=smoothstep(.001,.037,-delta);
 float tint=.029*face-.018*opposition+.015*gauss((delta-.021)/.011)*smoothstep(.0,.0019,h);
 response+=tint*vec3(.88,.93,1.);
 response=clamp(response,vec3(-.06),vec3(.079));
 response=mix(response*.60,response*.90,smoothstep(-.032,.045,dot(response,vec3(.26,.62,.12))));
 float crestCatch=smoothstep(.0,.0029,h)*gauss((delta-.014)/.0085);
 response+=vec3(.038,.042,.049)*crestCatch;
 float soft=fade*strength*smoothstep(.718,.79,uv.y);
 if(tide>1.5){
   vec2 shift=vec2(slopes.x*79.,slopes.y*312.);
   vec3 rolled=textureLod(photo,uv+shift/resolution,.65).rgb;
   vec3 unbent=textureLod(photo,uv,.65).rgb;
   response=response*.915+(rolled-unbent)*.79;
 }
 surfaceMove+=soft*vec2(slopes.x*62.,slopes.y*234.)/resolution;
 frag=vec4(seaLight(uv,base+soft*response),1.);
}

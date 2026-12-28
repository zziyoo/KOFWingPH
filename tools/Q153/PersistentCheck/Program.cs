using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
if(args.Length!=8)throw new ArgumentException("RootCheck DETECTOR COMMAND OPENING PHYSICAL ROOT NATIVE_DIR POSITIVE STANDING");
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
var bytes=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var body=File.ReadAllBytes(args[2]);var physical=File.ReadAllBytes(args[3]);var root=File.ReadAllBytes(args[4]);
var detector=SourceOrderedDetectorProgram.Parse(bytes,Hash(bytes),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(body,Hash(body),detector);
var clock=SourceOpeningPhysicalCommandClock.Parse(physical,Hash(physical),detector,opening);
var program=SourceOpeningRootNegativeProgram.Parse(root,Hash(root));
var pos=File.ReadAllBytes(args[6]);NativeRootCheck.Positive=SourceOpeningRootPositiveProgram.Parse(pos,Hash(pos));
NativeRootCheck.NegativeThree=SourceOpeningRootNegativeThreeProgram.Parse(pos,Hash(pos));
NativeRootCheck.NegativeOne=SourceOpeningRootNegativeOneProgram.Parse(pos,Hash(pos));
var stand=File.ReadAllBytes(args[7]);NativeRootCheck.Standing=SourceOpeningAuthoredStandingProgram.Parse(stand,Hash(stand));
if(Environment.GetEnvironmentVariable("Q156_WIN_PRODUCT") is string winPath){var win=File.ReadAllBytes(winPath);var walkPath=Environment.GetEnvironmentVariable("Q157_WALK_PRODUCT");var walk=walkPath==null?null:File.ReadAllBytes(walkPath);var normalPath=Environment.GetEnvironmentVariable("Q158_NORMAL_PRODUCT");var normal=normalPath==null?null:File.ReadAllBytes(normalPath);var contactPath=Environment.GetEnvironmentVariable("Q159_CONTACT_PRODUCT");var contact=contactPath==null?null:File.ReadAllBytes(contactPath);NativeRootCheck.Graph(detector,opening,clock,program,args[5],SourceOpeningWinObserverProgram.Parse(win,Hash(win)),walk==null?null:SourceOpeningWalkProgram.Parse(walk,Hash(walk)),normal==null?null:SourceOpeningNormalProgram.Parse(normal,Hash(normal)),contact==null?null:SourceOpeningContactProgram.Parse(contact,Hash(contact)));return;}
if(Environment.GetEnvironmentVariable("Q155_GRAPH")=="1"){NativeRootCheck.Graph(detector,opening,clock,program,args[5]);return;}
if(Environment.GetEnvironmentVariable("Q154_MIRROR")=="1"){NativeRootCheck.Mirror(detector,opening,clock,program,args[5]);return;}
if(Environment.GetEnvironmentVariable("Q153_FOCUS")!="1")NativeRootCheck.StandRoundOnly(args[5]);
if(Environment.GetEnvironmentVariable("Q153_FOCUS")!="1")NativeRootCheck.NegativeThreeOnly(args[5]);
if(Environment.GetEnvironmentVariable("Q153_FOCUS")!="1")NativeRootCheck.PositiveOnly(args[5]);
int rejected=0;
try{var b=stand.Concat(new byte[]{32}).ToArray();SourceOpeningAuthoredStandingProgram.Parse(b,Hash(b));}catch(ArgumentException){rejected++;}
if(rejected!=1)throw new InvalidDataException("modified standing pin accepted");
try{var tampered=pos.Concat(new byte[]{32}).ToArray();SourceOpeningRootNegativeOneProgram.Parse(tampered,Hash(tampered));}catch(ArgumentException){rejected++;}
if(rejected!=2)throw new InvalidDataException("modified negative one pin accepted");
try{var tampered=pos.Concat(new byte[]{32}).ToArray();SourceOpeningRootNegativeThreeProgram.Parse(tampered,Hash(tampered));}catch(ArgumentException){rejected++;}
if(rejected!=3)throw new InvalidDataException("modified negative three pin accepted");
try{var tampered=pos.Concat(new byte[]{32}).ToArray();SourceOpeningRootPositiveProgram.Parse(tampered,Hash(tampered));}catch(ArgumentException){rejected++;}
if(rejected!=4)throw new InvalidDataException("modified positive pin accepted");
var bad=root.Concat(new byte[]{32}).ToArray();try{SourceOpeningRootNegativeProgram.Parse(bad,Hash(bad));}catch(ArgumentException){rejected++;}
if(rejected!=5)throw new InvalidDataException("modified source pin accepted");
rejected+=NativeRootCheck.Refusals(detector,opening,clock,program,args[5]);
Console.WriteLine($"root source and transactional refusal cases {rejected}");
if(Environment.GetEnvironmentVariable("Q153_EXPANDED")=="1")NativeRootCheck.Run(detector,opening,clock,program,args[5],idleTail:true,expanded:true);
else NativeRootCheck.Run(detector,opening,clock,program,args[5],idleTail:true);
static class InputAdapter
{
    public static SourceOpeningPhysicalSample Sample(int native,int facing)
    {
        if(native<0||(native&~2047)!=0)throw new ArgumentException("Unproved native input bits.");
        InputBits[] bits=[InputBits.Up,InputBits.Down,InputBits.Left,InputBits.Right,InputBits.LightKick,InputBits.HeavyKick,InputBits.SourceC,
            InputBits.LightPunch,InputBits.HeavyPunch,InputBits.SourceZ,InputBits.Start];
        InputBits held=0;for(int i=0;i<bits.Length;i++)if((native&(1<<i))!=0)held|=bits[i];
        return new(held,facing);
    }
}

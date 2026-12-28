using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace KR74.Aam30
{
    // Entirely original PCM. Keep the game's spatial routing and use the
    // actual motor Activate / Destruct and StartMissile Doppler lifecycle.
    internal static class AamAudio
    {
        static AudioClip[] clips;
        static AudioClip[] Load()
        {
            if(clips!=null && clips.All(c=>c))return clips;
            using(var stream=typeof(AamAudio).Assembly.GetManifestResourceStream("KR74.Aam30.Motor.bin"))
            using(var input=new BinaryReader(stream)) {
                if(input.ReadInt32()!=0x3153524b || input.ReadInt32()!=44100)throw new InvalidDataException("Motor bank");
                string[] names={"Ignition","Boost","Sustain","Sprint"};
                var output=new AudioClip[names.Length];
                for(int i=0;i<names.Length;i++) {
                    int count=input.ReadInt32();
                    if(count<=0 || count>300000) throw new InvalidDataException(names[i]);
                    var bytes=input.ReadBytes(count*2);
                    if(bytes.Length!=count*2) throw new EndOfStreamException();
                    var mono=new float[count];
                    for(int j=0;j<count;j++)mono[j]=(short)(bytes[2*j]|(bytes[2*j+1]<<8))*(1f/32768f);
                    var clip=AudioClip.Create("AAM30_"+names[i],count,1,44100,false);
                    clip.hideFlags=HideFlags.HideAndDontSave;
                    if(!clip.SetData(mono,0))throw new InvalidDataException(names[i]);
                    output[i]=clip;
                }
                if(stream.Position!=stream.Length)throw new InvalidDataException("Motor bank length");
                return clips=output;
            }
        }

        internal static void Configure(Missile missile)
        {
            var motors=AamDynamics.Motors(missile);
            var field=AccessTools.Field(motors.GetType().GetElementType(),"audioSources");
            AudioSource[] Read(int i)=>(AudioSource[])field.GetValue(motors.GetValue(i));
            var launch=Read(0);
            var cruise=Read(1);
            if(launch.Length!=2 || cruise.Length!=1 ||
               launch.Concat(cruise).Any(s=>!s || !s.transform.IsChildOf(missile.transform)))
                throw new InvalidOperationException("Scythe audio routing changed.");
            var bank=Load();
            void Bind(AudioSource output,int index) {
                output.playOnAwake=false;
                output.loop=false;
                output.pitch=1;
                output.clip=bank[index];
            }
            Bind(launch[0],0);
            Bind(launch[1],1);
            Bind(cruise[0],2);
            // Separate voice to prevent the launch transient from replaying or
            // a second Doppler registration on the same booster source.
            var src=launch[1];
            var sprint=src.gameObject.AddComponent<AudioSource>();
            Bind(sprint,3);
            sprint.outputAudioMixerGroup=src.outputAudioMixerGroup;
            sprint.volume=src.volume;
            sprint.minDistance=src.minDistance;
            sprint.maxDistance=src.maxDistance;
            sprint.spatialBlend=src.spatialBlend;
            sprint.dopplerLevel=src.dopplerLevel;
            sprint.bypassEffects=src.bypassEffects;
            sprint.bypassListenerEffects=src.bypassListenerEffects;
            sprint.bypassReverbZones=src.bypassReverbZones;
            sprint.priority=src.priority;
            sprint.rolloffMode=src.rolloffMode;
            foreach(var k in new[]{AudioSourceCurveType.CustomRolloff,AudioSourceCurveType.SpatialBlend,
                AudioSourceCurveType.Spread,AudioSourceCurveType.ReverbZoneMix}) {
                var curve=src.GetCustomCurve(k);
                if(curve!=null && curve.length>0)sprint.SetCustomCurve(k,curve);
            }
            field.SetValue(motors.GetValue(2),new[]{sprint});
        }
    }
}

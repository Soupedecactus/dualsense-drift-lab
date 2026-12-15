using System;
using System.IO;
using System.Linq;

namespace DriftLab
{
    internal interface IFlashLink
    {
        uint NvsState();          // [3,3], u32 BE from bytes 1-4 of 0x81
        void Unlock();            // [3,2,101,50,64,12]
        void Lock();              // [3,1]
        ushort[] Values();        // three identical [12,2] reads, NVS must be locked
    }

    // One permanent save of the RAM calibration already measured on this specific controller.
    // Sends no calibration command: the NVS cycle only copies what is in RAM.
    internal static class FlashLogic
    {
        public const uint Locked=0x03030201, Unlocked=0x03030200, PendingReboot=0x15010100;

        // Values read after the temporary centre pass (backups/20261215T114735800Z) and re-read before the flash.
        public static readonly ushort[] Expected={377,476,252,482,3689,3625,3646,3650,1964,2048,1983,2130};

        public static string Run(IFlashLink link,Action<string> log)
        {
            uint state=link.NvsState();
            if(state!=Locked) throw new InvalidDataException("NVS non verrouillée avant la sauvegarde ("+state.ToString("X8")+"). Aucune commande.");
            if(!Expected.SequenceEqual(link.Values())) throw new InvalidDataException("Les valeurs en RAM ne sont plus celles de l'essai. Aucune commande.");
            Exception unlockError=null;
            log("Déverrouillage (une seule tentative).");
            try { link.Unlock(); } catch(Exception e) { unlockError=e; log("Déverrouillage : "+e.Message); }
            // Always close, whatever happened above. Lock only, never a second unlock.
            bool locked=false;
            for(int attempt=1;attempt<=2 && !locked;attempt++) {
                try { link.Lock(); locked=true; log("Verrouillage envoyé (essai "+attempt+")."); }
                catch(Exception e) { log("Verrouillage essai "+attempt+" : "+e.Message); }
            }
            uint after;
            try { after=link.NvsState(); }
            catch(Exception e) {
                throw new InvalidDataException("État final illisible ("+e.Message+"). Verrou "+(locked?"envoyé":"NON envoyé")+
                    (unlockError!=null?", déverrouillage en erreur":"")+". Sauvegarde NON confirmée. N'ouvrir aucun outil de calibration, éteindre la manette.");
            }
            log("État NVS final : "+after.ToString("X8"));
            if(after==Unlocked)
                throw new InvalidDataException("NVS TOUJOURS DÉVERROUILLÉE : tout outil de calibration écrirait de façon permanente. Éteindre la manette sans rien lancer.");
            if(after!=Locked && after!=PendingReboot)
                throw new InvalidDataException("Sauvegarde non confirmée : NVS dans un état inattendu. Ne rien envoyer, éteindre la manette.");
            if(unlockError!=null) throw new InvalidDataException("Déverrouillage en erreur. Sauvegarde non confirmée, NVS refermée.");
            if(after==PendingReboot) return "redémarrage en attente";
            if(!Expected.SequenceEqual(link.Values())) throw new InvalidDataException("Valeurs modifiées pendant la sauvegarde.");
            return "verrouillée";
        }
    }
}

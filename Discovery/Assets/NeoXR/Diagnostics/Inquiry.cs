using System;

namespace NeoXR.Diagnostics
{
    [Serializable] internal sealed class InquiryItem
    {
        public string foundation, question, reason, explain;
        public string[] options;
        public int key;
    }

    // Values 1..3 encode choices, 4 is uncertainty. Zero always means no evidence.
    [Serializable] internal sealed class Evidence
    {
        public int conditions, checkFirst, wrongChoices;
        public int crossings, prior, prediction, probe, attempts, firstTransfer, transfer, reflections, review, reviews;
        public long due;
        public bool guided, practical, practicalSpatial;
        public int practicalTries, firstPractical;
        public int[] forecast=new int[3], observed=new int[3];
        public int NextBath {
            get { for(int i=0;i<3;i++)if(observed[i]==0)return i;return 3; }
        }
        public bool Valid=>forecast?.Length==3 && observed?.Length==3 &&
            Consistent();
        bool Consistent()
        {
            for(int k=0;k<3;k++)
                if(forecast[k]<0 || forecast[k]>4 || observed[k]<0 || observed[k]>3 ||
                    (observed[k]!=0 && forecast[k]==0))return false;
            return true;
        }
        public bool Record(int sample,int flux)
        {
            if(sample<0 || sample>=3 || sample!=NextBath || forecast[sample]==0)return false;
            observed[sample]=flux+1;
            return true;
        }
        public bool Submit(int choice,int key,long now,bool delayed)
        {
            if(choice<0 || choice>2)return false;
            if(delayed){
                if(due==0 || now<due)return false;
                reviews++;review=choice+1;
            }
            else {
                if(attempts++==0)firstTransfer=choice+1;
                transfer=choice+1;
            }
            bool ok=choice==key;
            if(delayed || ok)due=now+(ok?7L:1L)*TimeSpan.TicksPerDay;
            return ok;
        }
        public string Status(bool examCorrect,long now)
        {
            if(due>0 && now>=due)return "Rappel disponible";
            if(review>0 && review!=transfer)return "Rappel à retravailler";
            if(transfer==0 || due==0 || reflections!=2)return "Transfert à faire";
            if(!examCorrect)return "Test à retravailler";
            return attempts==1 && !guided && practicalTries<=1?"Transfert réussi au premier essai":"Transfert accompagné";
        }
    }
    [Serializable] internal sealed class Notebook
    {
        public Evidence[] notes=new Evidence[14];
        public Evidence At(int i)
        {
            if(notes?.Length!=14)notes=new Evidence[14];
            if(notes[i]==null || !notes[i].Valid)notes[i]=new Evidence();
            return notes[i];
        }
    }
}

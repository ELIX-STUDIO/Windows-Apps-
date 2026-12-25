using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
namespace PulseExplorer {
    public static class FileHash {
        public static string Compute(string path,CancellationToken token,Action<int> progress) {
            token.ThrowIfCancellationRequested();
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan))
            using(var sha=SHA256.Create()) {
                byte[] buffer=new byte[1024*1024];long length=file.Length,total=0;int count,last=-1;
                while(true){
                    token.ThrowIfCancellationRequested();
                    count=file.Read(buffer,0,buffer.Length);if(count==0)break;
                    sha.TransformBlock(buffer,0,count,buffer,0);total+=count;
                    int percent=length==0?100:(int)Math.Min(100,100.0*total/length);
                    if(percent!=last){last=percent;if(progress!=null)progress(percent);}
                }
                token.ThrowIfCancellationRequested();
                sha.TransformFinalBlock(new byte[0],0,0);
                if(progress!=null&&last!=100)progress(100);
                return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
            }
        }
    }
}

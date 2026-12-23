using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("0.2.0.2")]
[assembly: System.Reflection.AssemblyCompany("PotatoRui")]

internal sealed class Updates {
    internal const int Code = 2;
    internal const string Version = "0.2.0-preview.1";
    const string Modulus = "sd7uelYjBx7KnuOc06FFvgWm3UvVr8+JMs95NlxarYTRO3DbQRLII3GUEmkn3WRFpKw2pQmxDWDY2/fWLac1fYNhx8ZuDtvSqYBLz4TN4q3cQE2y1cIqGyUaq9dV4CVQjXuQ2f/gEu6Lyudd5oud8BJdHgLBtEon84UWopq4+OUSOv9AGg8MvbDertMJBAoeps3BaS6hfAeOBQGvxhP6ang8BQlc0Kre/TWciSwHaEEGUgFhfj/1z8AZ9czH8rAkf5JmAE7ogl8vJ5gnicHDgHzMnzIXgdM1WJ+wH3vkz1lCk3QwF/Ahl5LESeBNSq3xz7W0UZE8OhkeG/LxNACTj/N900CZ+DfOPwHpRk3Ss2YzBAceh75u1DOmhsYWewIGWtGiIugXV/rv7O3UgE6M8C880irtiJ9bc62Xi9chwiQivjImSSPqMVBRSDFAsCSr2yHc6Kv/3wvW0Ldf229LuZ9y6q0+n3XXWVO/ENvtuRXIG+cE9eV6T2psn5ll55bF";
    const string Repo = "ludomtechnologies/ludom-vpn-win";
    internal readonly int Build;
    internal readonly string Tag;
    readonly string hash;

    internal Updates(string manifest) {
        var fields = manifest.Trim().Split(' ');
        if (fields.Length != 5 || fields[0] != "ludom-win" ||
            !Regex.IsMatch(fields[1], @"^[1-9][0-9]{0,9}$") ||
            !Regex.IsMatch(fields[2], @"^v\d+\.\d+\.\d+(-preview\.\d+)?$") ||
            !Regex.IsMatch(fields[3], @"^[0-9a-f]{64}$"))
            throw new InvalidDataException("Invalid update information.");
        using (var rsa = new RSACryptoServiceProvider()) {
            rsa.PersistKeyInCsp = false;
            rsa.ImportParameters(new RSAParameters {
                Modulus = Convert.FromBase64String(Modulus), Exponent = new byte[]{1,0,1}
            });
            var data = Encoding.ASCII.GetBytes(string.Join(" ",fields,0,4));
            if (!rsa.VerifyData(data,"SHA256",Convert.FromBase64String(fields[4])))
                throw new InvalidDataException("Invalid update signature.");
        }
        Build = int.Parse(fields[1]);
        Tag = fields[2];
        hash = fields[3];
    }

    static byte[] Fetch(string url, int limit) {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.UserAgent = "LudomVPN/" + Version;
        request.Timeout = 15000;
        request.ReadWriteTimeout = 20000;
        using (var response = request.GetResponse())
        using (var stream = response.GetResponseStream())
        using (var buffer = new MemoryStream()) {
            var block = new byte[16384];
            int n;
            while ((n = stream.Read(block,0,block.Length)) > 0) {
                if (buffer.Length + n > limit) throw new InvalidDataException("Update too large.");
                buffer.Write(block,0,n);
            }
            return buffer.ToArray();
        }
    }

    internal static Updates Check() {
        return new Updates(Encoding.ASCII.GetString(Fetch("https://raw.githubusercontent.com/"+Repo+"/main/update.txt",4096)));
    }

    internal bool Matches(byte[] bytes) {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant() == hash;
    }

    internal void Install(string path) {
        if (Build <= Code) throw new InvalidOperationException("Already current.");
        var bytes = Fetch("https://github.com/"+Repo+"/releases/download/"+Tag+"/LudomVPN.exe",32*1024*1024);
        if (!Matches(bytes)) throw new InvalidDataException("Download verification failed.");
        Replace(path,bytes);
    }

    internal static void Replace(string path, byte[] bytes) {
        string temp = path+"."+Guid.NewGuid().ToString("N")+".new";
        string backup = path+"."+Guid.NewGuid().ToString("N")+".bak";
        using (var output = new FileStream(temp, FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            output.Write(bytes,0,bytes.Length);
            output.Flush(true);
        }
        try {
            File.Move(path,backup);
            try { File.Move(temp,path); }
            catch { File.Move(backup,path); throw; }
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

partial class Ludom {
    bool checking;
    readonly Button updateButton = new Button { Text="Check for updates", AutoSize=true, Dock=DockStyle.Right };
    void SetupUpdates() {
        var bar=new Panel { Dock=DockStyle.Top,Height=52 };
        bar.Controls.Add(new Label { Text="Ludom VPN   "+Updates.Version, Font=new Font("Segoe UI",16,FontStyle.Bold),Dock=DockStyle.Fill,TextAlign=System.Drawing.ContentAlignment.MiddleLeft });
        bar.Controls.Add(updateButton);
        Controls.Add(bar);
        Shown += async (s,e)=>await CheckUpdates(false);
        updateButton.Click += async (s,e)=>await CheckUpdates(true);
    }

    async Task CheckUpdates(bool manual) {
        if (checking || busy) return;
        bool installing=false;
        checking=true;
        updateButton.Enabled=false;
        try {
            var release=await Task.Run(()=>Updates.Check());
            if (IsDisposed || busy) return;
            if (release.Build <= Updates.Code) {
                if (manual) MessageBox.Show(this,"Your version is up to date.","Ludom VPN");
                return;
            }
            if (MessageBox.Show(this,"Download and install "+release.Tag+"? Ludom VPN will close after updating. Reopen it to use the new version.","Update available",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            installing=true;
            busy=true;
            actions.Enabled=false;
            try {
                status.Text="Downloading and verifying "+release.Tag+"...";
                string path=Application.ExecutablePath;
                await Task.Run(()=>release.Install(path));
            } finally {
                busy=false;
                actions.Enabled=true;
            }
            MessageBox.Show(this,"Update installed. Reopen Ludom VPN to continue.","Ludom VPN");
            Close();
        } catch(Exception ex) {
            if (!IsDisposed && (manual || installing))
                status.Text="Update failed: "+ex.Message;
        } finally {
            checking=false;
            if (!IsDisposed) updateButton.Enabled=true;
        }
    }
}

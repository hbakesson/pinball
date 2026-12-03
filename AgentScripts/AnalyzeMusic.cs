var srcs = GameObject.Find("MusicStems").GetComponents<AudioSource>();
var sb = new System.Text.StringBuilder();
foreach (var s in srcs)
{
    var c = s.clip; var d = new float[c.samples * c.channels]; c.GetData(d, 0);
    double sum = 0; float peak = 0; int clip = 0;
    foreach (var v in d) { sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); if (Mathf.Abs(v) > 0.99f) clip++; }
    float rms = Mathf.Sqrt((float)(sum / d.Length));
    // loop seam: compare last and first frames
    float seam = Mathf.Max(Mathf.Abs(d[d.Length - 2] - d[0]), Mathf.Abs(d[d.Length - 1] - d[1]));
    // typical sample-to-sample step for reference
    double step = 0; for (int i = 2; i < 200000; i += 2) step += Mathf.Abs(d[i] - d[i - 2]); step /= 100000;
    // stereo width: correlation L/R
    double lr = 0, ll = 0, rr = 0; for (int i = 0; i < d.Length; i += 2) { lr += d[i] * d[i + 1]; ll += d[i] * d[i]; rr += d[i + 1] * d[i + 1]; }
    float corr = (float)(lr / System.Math.Sqrt(ll * rr + 1e-12));
    sb.Append($"{c.name}: rms={20*Mathf.Log10(rms+1e-9f):F1}dBFS peak={peak:F2} clipped={clip} seamJump={seam:F4} avgStep={step:F4} LRcorr={corr:F2}\n");
}
return sb.ToString();

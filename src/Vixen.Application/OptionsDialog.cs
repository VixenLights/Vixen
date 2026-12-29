using Common.AudioPlayer;
using Common.Controls;
using Common.Controls.Theme;

namespace VixenApplication
{
	public partial class OptionsDialog : BaseForm
	{
		public OptionsDialog()
		{
			InitializeComponent();
			ThemeUpdateControls.UpdateControls(this);
		}

		private void OptionsDialog_Load(object sender, EventArgs e)
		{
			ctlUpdateInteral.Value = Vixen.Sys.VixenSystem.DefaultUpdateInterval;
			wasapiLatency.Value = AudioOutputManager.Instance().Latency;
			chkBoxClearEffectCacheOnExit.Checked = Vixen.Sys.VixenSystem.ClearEffectCacheOnExit;
			cmbBoxVideoEffectCacheFileType.Items.Clear();
			foreach (var cacheFileType in Vixen.Sys.VideoEffectCacheFileTypes.Supported)
			{
				cmbBoxVideoEffectCacheFileType.Items.Add(cacheFileType);
			}
			cmbBoxVideoEffectCacheFileType.SelectedItem = Vixen.Sys.VideoEffectCacheFileTypes.Normalize(Vixen.Sys.VixenSystem.VideoEffect_CacheFileType);

			ToolTip toolTipVideoEffectCache = new ToolTip();
			toolTipVideoEffectCache.AutoPopDelay = 5000;
			toolTipVideoEffectCache.InitialDelay = 1000;
			toolTipVideoEffectCache.ReshowDelay = 500;
			toolTipVideoEffectCache.ShowAlways = true;

			toolTipVideoEffectCache.SetToolTip(this.chkBoxClearEffectCacheOnExit, "Frees disk space, but adds some\ntime to rebuild at sequence open");
			toolTipVideoEffectCache.SetToolTip(this.cmbBoxVideoEffectCacheFileType, "bmp - Fastest/Bigger\npng - Fast/Smaller");
		}

		private void btnOK_Click(object sender, EventArgs e)
		{
			Vixen.Sys.VixenSystem.DefaultUpdateInterval = (int)ctlUpdateInteral.Value;
			AudioOutputManager.Instance().Latency = (int)wasapiLatency.Value;
			Vixen.Sys.VixenSystem.ClearEffectCacheOnExit = chkBoxClearEffectCacheOnExit.Checked;
			Vixen.Sys.VixenSystem.VideoEffect_CacheFileType = Vixen.Sys.VideoEffectCacheFileTypes.Normalize(cmbBoxVideoEffectCacheFileType.SelectedItem as string);
		}
	}
}

using System.Configuration;

namespace DCST4.Properties
{
    [SettingsProvider(typeof(CustomFileSettingsProvider))]
    internal sealed class Settings : ApplicationSettingsBase
    {
        public static Settings Default { get; } = (Settings)Synchronized(new Settings());

        /// <summary>
        /// Puts every setting except <paramref name="keep"/> back to its <see cref="DefaultSettingValueAttribute"/>, in memory.
        /// <see cref="ApplicationSettingsBase.Reset"/> cannot do it, as the provider is not an IApplicationSettingsProvider.
        /// </summary>
        public void ResetToDefaults(params string[] keep)
        {
            foreach (SettingsProperty property in Properties)
            {
                if (System.Array.IndexOf(keep, property.Name) >= 0) continue;
                var value = new SettingsPropertyValue(property) { SerializedValue = property.DefaultValue, Deserialized = false };
                this[property.Name] = value.PropertyValue;
            }
        }

        // ------------------------------------------------------------ Connection
        [UserScopedSetting, DefaultSettingValue("DCST4")]
        public string CallingAET { get => (string)this[nameof(CallingAET)]; set => this[nameof(CallingAET)] = value; }

        [UserScopedSetting, DefaultSettingValue("ServerAET")]
        public string ServerAET { get => (string)this[nameof(ServerAET)]; set => this[nameof(ServerAET)] = value; }

        [UserScopedSetting, DefaultSettingValue("ServerHostname")]
        public string ServerHost { get => (string)this[nameof(ServerHost)]; set => this[nameof(ServerHost)] = value; }

        [UserScopedSetting, DefaultSettingValue("104")]
        public int ServerPort { get => (int)this[nameof(ServerPort)]; set => this[nameof(ServerPort)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool UseTLS { get => (bool)this[nameof(UseTLS)]; set => this[nameof(UseTLS)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool TlsIgnoreCertErrors { get => (bool)this[nameof(TlsIgnoreCertErrors)]; set => this[nameof(TlsIgnoreCertErrors)] = value; }

        /// <summary>Thumbprint of the client certificate in CurrentUser\My. Empty = no client certificate.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string TlsClientCertThumbprint { get => (string)this[nameof(TlsClientCertThumbprint)]; set => this[nameof(TlsClientCertThumbprint)] = value; }

        /// <summary>Send C-FIND, C-MOVE and C-GET to the server below instead of the destination. Saved with the profile too.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool QrUseSeparateServer { get => (bool)this[nameof(QrUseSeparateServer)]; set => this[nameof(QrUseSeparateServer)] = value; }

        [UserScopedSetting, DefaultSettingValue("")]
        public string QrServerAET { get => (string)this[nameof(QrServerAET)]; set => this[nameof(QrServerAET)] = value; }

        [UserScopedSetting, DefaultSettingValue("")]
        public string QrServerHost { get => (string)this[nameof(QrServerHost)]; set => this[nameof(QrServerHost)] = value; }

        [UserScopedSetting, DefaultSettingValue("104")]
        public int QrServerPort { get => (int)this[nameof(QrServerPort)]; set => this[nameof(QrServerPort)] = value; }

        /// <summary>The disk wall of the destination's host in MB/s, 0 when not known. Saved with the profile too.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public double DiskWallMegabytesPerSecond { get => (double)this[nameof(DiskWallMegabytesPerSecond)]; set => this[nameof(DiskWallMegabytesPerSecond)] = value; }

        /// <summary>The disk wall of the destination's host in small files per second, 0 when not known. Saved with the profile too.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public double DiskWallFilesPerSecond { get => (double)this[nameof(DiskWallFilesPerSecond)]; set => this[nameof(DiskWallFilesPerSecond)] = value; }

        /// <summary>How the disk wall was measured. Saved with the profile too.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string DiskWallNote { get => (string)this[nameof(DiskWallNote)]; set => this[nameof(DiskWallNote)] = value; }

        /// <summary>Saved destination profiles, serialized as XML.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string ConnectionProfiles { get => (string)this[nameof(ConnectionProfiles)]; set => this[nameof(ConnectionProfiles)] = value; }

        // ------------------------------------------------------------ Network and logging
        [UserScopedSetting, DefaultSettingValue("10")]
        public int ConnectionTimeoutSeconds { get => (int)this[nameof(ConnectionTimeoutSeconds)]; set => this[nameof(ConnectionTimeoutSeconds)] = value; }

        [UserScopedSetting, DefaultSettingValue("10")]
        public int AssociationTimeoutSeconds { get => (int)this[nameof(AssociationTimeoutSeconds)]; set => this[nameof(AssociationTimeoutSeconds)] = value; }

        /// <summary>Time to wait for each response, in seconds. 0 = no limit.</summary>
        [UserScopedSetting, DefaultSettingValue("60")]
        public int ResponseTimeoutSeconds { get => (int)this[nameof(ResponseTimeoutSeconds)]; set => this[nameof(ResponseTimeoutSeconds)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool Client_LogDimseDatasets { get => (bool)this[nameof(Client_LogDimseDatasets)]; set => this[nameof(Client_LogDimseDatasets)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool Client_LogDataPDUs { get => (bool)this[nameof(Client_LogDataPDUs)]; set => this[nameof(Client_LogDataPDUs)] = value; }

        // ------------------------------------------------------------ Exam
        [UserScopedSetting, DefaultSettingValue("CT")]
        public string Modality { get => (string)this[nameof(Modality)]; set => this[nameof(Modality)] = value; }

        /// <summary>Which image of the modality: the id of the dataset profile that makes it. Empty = its ordinary image.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string ImageObject { get => (string)this[nameof(ImageObject)]; set => this[nameof(ImageObject)] = value; }

        [UserScopedSetting, DefaultSettingValue("")]
        public string ExamType{ get => (string)this[nameof(ExamType)]; set => this[nameof(ExamType)] = value; }

        [UserScopedSetting, DefaultSettingValue("1")]
        public int SeriesCount { get => (int)this[nameof(SeriesCount)]; set => this[nameof(SeriesCount)] = value; }

        [UserScopedSetting, DefaultSettingValue("0")]
        public int ImagesPerSeries { get => (int)this[nameof(ImagesPerSeries)]; set => this[nameof(ImagesPerSeries)] = value; }

        [UserScopedSetting, DefaultSettingValue("0")]
        public int Rows { get => (int)this[nameof(Rows)]; set => this[nameof(Rows)] = value; }

        [UserScopedSetting, DefaultSettingValue("0")]
        public int Columns { get => (int)this[nameof(Columns)]; set => this[nameof(Columns)] = value; }

        [UserScopedSetting, DefaultSettingValue("0")]
        public int BitsStored { get => (int)this[nameof(BitsStored)]; set => this[nameof(BitsStored)] = value; }

        /// <summary>Frames per image of a multi-frame modality. 0 = never set: the modality's own number.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public int FramesPerImage { get => (int)this[nameof(FramesPerImage)]; set => this[nameof(FramesPerImage)] = value; }


        [UserScopedSetting, DefaultSettingValue("ISO_IR 100")]
        public string CharacterSet{ get => (string)this[nameof(CharacterSet)]; set => this[nameof(CharacterSet)] = value; }

        /// <summary>Transfer Syntax UID.</summary>
        [UserScopedSetting, DefaultSettingValue("1.2.840.10008.1.2.1")]
        public string TransferSyntax { get => (string)this[nameof(TransferSyntax)]; set => this[nameof(TransferSyntax)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool AllowFallback { get => (bool)this[nameof(AllowFallback)]; set => this[nameof(AllowFallback)] = value; }

        [UserScopedSetting, DefaultSettingValue("0")]
        public int MinAge { get => (int)this[nameof(MinAge)]; set => this[nameof(MinAge)] = value; }

        [UserScopedSetting, DefaultSettingValue("100")]
        public int MaxAge { get => (int)this[nameof(MaxAge)]; set => this[nameof(MaxAge)] = value; }

        /// <summary>Draw new Auto values after each run. Off: they stay until New values is clicked or the program restarts.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool NewValuesAfterRun { get => (bool)this[nameof(NewValuesAfterRun)]; set => this[nameof(NewValuesAfterRun)] = value; }

        /// <summary>How an Auto patient name is made, in Generate &amp; Send and in test-suite datasets: a TestPatientNaming name.</summary>
        [UserScopedSetting, DefaultSettingValue("MarkedTestName")]
        public string TestPatientNaming { get => (string)this[nameof(TestPatientNaming)]; set => this[nameof(TestPatientNaming)] = value; }

        /// <summary>Where an Auto Patient ID comes from, in Generate &amp; Send and in test-suite datasets: a TestPatientIdSource name.</summary>
        [UserScopedSetting, DefaultSettingValue("Random")]
        public string TestPatientIdSource { get => (string)this[nameof(TestPatientIdSource)]; set => this[nameof(TestPatientIdSource)] = value; }

        /// <summary>Tags added on top of the fixed identifier fields, serialized as XML.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string AdditionalTags { get => (string)this[nameof(AdditionalTags)]; set => this[nameof(AdditionalTags)] = value; }

        /// <summary>Draw the black text box with the tags below in the upper left corner of each image.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool BurnInText { get => (bool)this[nameof(BurnInText)]; set => this[nameof(BurnInText)] = value; }

        /// <summary>The tags in the text box, as keywords. See BurnedInTagCatalog.</summary>
        [UserScopedSetting, DefaultSettingValue(Core.Generation.BurnedInTagCatalog.DefaultKeywords)]
        public string BurnInTags { get => (string)this[nameof(BurnInTags)]; set => this[nameof(BurnInTags)] = value; }

        /// <summary>How realistic the generated images are, as a RealismLevel name: Off, Low, Normal or High.</summary>
        [UserScopedSetting, DefaultSettingValue("Off")]
        public string RealismLevel { get => (string)this[nameof(RealismLevel)]; set => this[nameof(RealismLevel)] = value; }

        /// <summary>JPEG Baseline and Extended quality, 1-100. 0 = the encoder's default.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public int JpegQuality { get => (int)this[nameof(JpegQuality)]; set => this[nameof(JpegQuality)] = value; }

        /// <summary>JPEG 2000 (lossy) compression ratio, N for N:1. 0 = the encoder's default.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public int Jpeg2000Ratio { get => (int)this[nameof(Jpeg2000Ratio)]; set => this[nameof(Jpeg2000Ratio)] = value; }

        /// <summary>JPEG-LS Near-Lossless NEAR. 0 = the encoder's default.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public int JpegLsNear { get => (int)this[nameof(JpegLsNear)]; set => this[nameof(JpegLsNear)] = value; }

        /// <summary>H.264 bitrate in Mbit/s, written with a dot. Empty = the encoder's own choice.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string H264Mbps { get => (string)this[nameof(H264Mbps)]; set => this[nameof(H264Mbps)] = value; }

        /// <summary>Check GitHub at startup and open a window if there is a new version. Off: nothing is sent at startup.</summary>
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool ShowUpdateWindowAtStartup { get => (bool)this[nameof(ShowUpdateWindowAtStartup)]; set => this[nameof(ShowUpdateWindowAtStartup)] = value; }

        // ------------------------------------------------------------ Tests
        /// <summary>The AE title a PACS must know this computer by, for C-MOVE.</summary>
        [UserScopedSetting, DefaultSettingValue("DCST4")]
        public string LocalScpAe { get => (string)this[nameof(LocalScpAe)]; set => this[nameof(LocalScpAe)] = value; }

        [UserScopedSetting, DefaultSettingValue("11112")]
        public int LocalScpPort { get => (int)this[nameof(LocalScpPort)]; set => this[nameof(LocalScpPort)] = value; }

        /// <summary>UIDs in test datasets start with this root.</summary>
        [UserScopedSetting, DefaultSettingValue("2.25")]
        public string TestUidRoot { get => (string)this[nameof(TestUidRoot)]; set => this[nameof(TestUidRoot)] = value; }

        /// <summary>How long the Storage Commitment association stays open for the report. 0 releases at once.</summary>
        [UserScopedSetting, DefaultSettingValue("10")]
        public int CommitLingerSeconds { get => (int)this[nameof(CommitLingerSeconds)]; set => this[nameof(CommitLingerSeconds)] = value; }

        /// <summary>How long the Storage Commitment report may take.</summary>
        [UserScopedSetting, DefaultSettingValue("60")]
        public int CommitWaitSeconds { get => (int)this[nameof(CommitWaitSeconds)]; set => this[nameof(CommitWaitSeconds)] = value; }

        /// <summary>How long to go on listening for a late report.</summary>
        [UserScopedSetting, DefaultSettingValue("30")]
        public int CommitGraceSeconds { get => (int)this[nameof(CommitGraceSeconds)]; set => this[nameof(CommitGraceSeconds)] = value; }

        /// <summary>How many associations the limit test opens at most.</summary>
        [UserScopedSetting, DefaultSettingValue("10")]
        public int LimitMaxAssociations { get => (int)this[nameof(LimitMaxAssociations)]; set => this[nameof(LimitMaxAssociations)] = value; }

        /// <summary>How long to wait for an idle association to be ended.</summary>
        [UserScopedSetting, DefaultSettingValue("120")]
        public int LimitIdleWaitSeconds { get => (int)this[nameof(LimitIdleWaitSeconds)]; set => this[nameof(LimitIdleWaitSeconds)] = value; }

        /// <summary>How long to wait on a connection with no association request.</summary>
        [UserScopedSetting, DefaultSettingValue("60")]
        public int LimitArtimWaitSeconds { get => (int)this[nameof(LimitArtimWaitSeconds)]; set => this[nameof(LimitArtimWaitSeconds)] = value; }

        /// <summary>How long a fault test looks for the instance after a broken transfer.</summary>
        [UserScopedSetting, DefaultSettingValue("5")]
        public int FaultSettleSeconds { get => (int)this[nameof(FaultSettleSeconds)]; set => this[nameof(FaultSettleSeconds)] = value; }

        /// <summary>Thumbprint of an expired client certificate in CurrentUser\My for the TLS test, or empty for none.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string TlsExpiredClientCertThumbprint { get => (string)this[nameof(TlsExpiredClientCertThumbprint)]; set => this[nameof(TlsExpiredClientCertThumbprint)] = value; }

        /// <summary>How much worse a throughput or a p95 latency may be in a comparison of runs, in percent, before it is a regression.</summary>
        [UserScopedSetting, DefaultSettingValue("10")]
        public double CompareThresholdPercent { get => (double)this[nameof(CompareThresholdPercent)]; set => this[nameof(CompareThresholdPercent)] = value; }

        /// <summary>The settings of the Performance tab, as the JSON of a LoadSettings. Empty = the defaults.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string PerformanceSettings { get => (string)this[nameof(PerformanceSettings)]; set => this[nameof(PerformanceSettings)] = value; }

        /// <summary>Load, Ramp or Soak.</summary>
        [UserScopedSetting, DefaultSettingValue("Load")]
        public string PerformanceMode { get => (string)this[nameof(PerformanceMode)]; set => this[nameof(PerformanceMode)] = value; }

        /// <summary>What Measure disk wall writes and where, as the JSON of a DiskProbeSettings. Empty = the defaults, with no folder.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string DiskProbeSettings { get => (string)this[nameof(DiskProbeSettings)]; set => this[nameof(DiskProbeSettings)] = value; }
        // ------------------------------------------------------------ Output
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool SendImages { get => (bool)this[nameof(SendImages)]; set => this[nameof(SendImages)] = value; }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool SaveImages { get => (bool)this[nameof(SaveImages)]; set => this[nameof(SaveImages)] = value; }

        [UserScopedSetting, DefaultSettingValue("")]
        public string SaveFolder { get => (string)this[nameof(SaveFolder)]; set => this[nameof(SaveFolder)] = value; }

        /// <summary>Whether a run writes its JSON file, and the capability matrix as JSON.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool WriteResultJson { get => (bool)this[nameof(WriteResultJson)]; set => this[nameof(WriteResultJson)] = value; }

        /// <summary>Whether a run writes its CSV file, and the capability matrix and the chain as CSV.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool WriteResultCsv { get => (bool)this[nameof(WriteResultCsv)]; set => this[nameof(WriteResultCsv)] = value; }

        /// <summary>Whether a run writes its HTML report.</summary>
        [UserScopedSetting, DefaultSettingValue("True")]
        public bool WriteResultHtml { get => (bool)this[nameof(WriteResultHtml)]; set => this[nameof(WriteResultHtml)] = value; }

        /// <summary>Whether a Performance test writes its series files, one row per second, and the soak's windows file, while it runs.</summary>
        [UserScopedSetting, DefaultSettingValue("False")]
        public bool WriteResultSeries { get => (bool)this[nameof(WriteResultSeries)]; set => this[nameof(WriteResultSeries)] = value; }

        /// <summary>After a run, result files in the results folder older than this many days are deleted. 0 = never.</summary>
        [UserScopedSetting, DefaultSettingValue("0")]
        public int ResultsKeepDays { get => (int)this[nameof(ResultsKeepDays)]; set => this[nameof(ResultsKeepDays)] = value; }

        /// <summary>Where test runs write their JSON and CSV. Empty = the default folder under %LocalAppData%\DCST4.</summary>
        [UserScopedSetting, DefaultSettingValue("")]
        public string TestResultsFolder { get => (string)this[nameof(TestResultsFolder)]; set => this[nameof(TestResultsFolder)] = value; }
    }
}

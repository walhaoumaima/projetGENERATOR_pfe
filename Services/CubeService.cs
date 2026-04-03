using Microsoft.AnalysisServices;
using OLAPGenerator.Models;

namespace CubeManagerAPI.Services
{
    public class CubeService
    {
        private readonly IConfiguration _config;

        public CubeService(IConfiguration config) => _config = config;

        public void CreateCube(CubeRequest request)
        {
            string serverName = _config["SSAS:Server"] ?? "localhost";
            string dwConnString = _config.GetConnectionString("DW");

            Server server = new Server();
            try
            {
                server.Connect($"Data Source={serverName};Integrated Security=SSPI;");

                // 1. NETTOYAGE
                Database db = server.Databases.FindByName(request.CubeName);
                if (db != null) db.Drop();

                db = new Database(request.CubeName, request.CubeName);
                server.Databases.Add(db);
                db.Update();

                // 2. DATA SOURCE & DSV
                RelationalDataSource ds = db.DataSources.Add("DS_Main", "DS_Main");
                ds.ConnectionString = dwConnString;

                // SOLUTION : On utilise le mode 'Default' ou 'Inherit' 
                // pour que SSAS utilise la chaîne de connexion telle quelle.
                ds.ImpersonationInfo = new ImpersonationInfo(ImpersonationMode.Default);

                ds.Update();

                DataSourceView dsv = db.DataSourceViews.Add("DSV_Main", "DSV_Main");
                dsv.DataSourceID = ds.ID;
                dsv.Update();
                // 3. DIMENSIONS
                foreach (var dimReq in request.Dimensions)
                {
                    Dimension dim = db.Dimensions.Add(dimReq.Name, dimReq.Name);
                    dim.Source = new DataSourceViewBinding(dsv.ID);

                    for (int i = 0; i < dimReq.Attributes.Count; i++)
                    {
                        string attrName = dimReq.Attributes[i];
                        DimensionAttribute attr = dim.Attributes.Add(attrName, attrName);
                        // Utilisation du constructeur sécurisé
                        attr.KeyColumns.Add(new DataItem(dimReq.Name, attrName));
                        if (i == 0) attr.Usage = AttributeUsage.Key;
                    }
                    dim.Update();
                }

                // 4. CUBE
                Cube cube = db.Cubes.Add(request.CubeName, request.CubeName);
                cube.Source = new DataSourceViewBinding(dsv.ID);
                foreach (Dimension dbDim in db.Dimensions) { cube.Dimensions.Add(dbDim.ID); }

                // 5. GROUPE DE MESURES
                MeasureGroup mg = cube.MeasureGroups.Add("MG_" + request.CubeName, "MG_" + request.CubeName);
                mg.StorageMode = StorageMode.Molap;

                foreach (var mReq in request.Measures)
                {
                    Measure m = mg.Measures.Add(mReq.Name, mReq.Name);

                    // --- SOLUTION DÉFINITIVE POUR L'ERREUR DATA TYPE ---
                    // Au lieu de faire di.DataType = ..., on définit le type à l'initialisation
                    // Le type 'Double' est le plus sûr pour les calculs financiers d'AdventureWorks
                    m.Source = new DataItem(request.FactTable, mReq.Column, Microsoft.AnalysisServices.DataType.Double);

                    // On aligne la mesure sur le même type
                    m.DataType = MeasureDataType.Double;
                    m.AggregateFunction = GetAggregationFunction(mReq.Aggregation);
                    m.FormatString = "Currency";
                }

                // 6. RELATIONS
                foreach (CubeDimension cubeDim in cube.Dimensions)
                {
                    RegularMeasureGroupDimension mgDim = new RegularMeasureGroupDimension(cubeDim.ID);
                    mg.Dimensions.Add(mgDim);
                    Dimension dbDim = db.Dimensions.Find(cubeDim.ID);
                    MeasureGroupAttribute mgAttr = new MeasureGroupAttribute(dbDim.Attributes[0].ID);
                    mgAttr.Type = MeasureGroupAttributeType.Granularity;
                    mgAttr.KeyColumns.Add(new DataItem(request.FactTable, dbDim.Attributes[0].ID));
                    mgDim.Attributes.Add(mgAttr);
                }

                // 7. DÉPLOIEMENT
                cube.Update(UpdateOptions.ExpandFull);
                try { db.Process(ProcessType.ProcessFull); } catch { }
            }
            catch (Exception ex)
            {
                throw new Exception($"Erreur BI-AutoMate : {ex.Message}");
            }
            finally { if (server.Connected) server.Disconnect(); }
        }

        private AggregationFunction GetAggregationFunction(string aggregation)
        {
            return aggregation?.ToLower() switch
            {
                "sum" => AggregationFunction.Sum,
                "count" => AggregationFunction.Count,
                "min" => AggregationFunction.Min,
                "max" => AggregationFunction.Max,
                "distinctcount" => AggregationFunction.DistinctCount,
                _ => AggregationFunction.Sum
            };
        }
    }
}
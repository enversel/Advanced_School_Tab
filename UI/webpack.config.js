const path = require("path");
const MiniCssExtractPlugin = require("mini-css-extract-plugin");
const output = process.env.AST_UI_OUTPUT ||
  (process.env.CSII_LOCALMODSPATH && path.join(process.env.CSII_LOCALMODSPATH, "AdvancedSchoolTab")) ||
  (process.env.CSII_USERDATAPATH && path.join(process.env.CSII_USERDATAPATH, "Mods", "AdvancedSchoolTab")) ||
  path.join(__dirname,"dist");
module.exports = {
  mode: "production",
  entry: {"AdvancedSchoolTab":"./src/index.tsx"},
  externalsType: "window",
  externals: {react:"React","react-dom":"ReactDOM","cs2/modding":"cs2/modding","cs2/api":"cs2/api","cs2/l10n":"cs2/l10n"},
  module: {rules: [
    {test:/\.tsx?$/,use:"ts-loader",exclude:/node_modules/},
    {test:/\.css$/,use:[MiniCssExtractPlugin.loader,"css-loader"]}
  ]},
  resolve:{extensions:[".tsx",".ts",".js"]},
  output:{path:path.resolve(output),filename:"[name].mjs",library:{type:"module"},publicPath:"coui://ui-mods/"},
  experiments:{outputModule:true},
  plugins:[new MiniCssExtractPlugin({filename:"[name].css"})]
};

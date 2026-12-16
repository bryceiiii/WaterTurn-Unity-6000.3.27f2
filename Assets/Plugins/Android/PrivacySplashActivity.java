package com.lkkkll.tideturn;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.SharedPreferences;
import android.graphics.Color;
import android.os.Bundle;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

/**
 * Native Android launcher activity that presents the mandatory Privacy Policy consent modal
 * BEFORE UnityPlayerGameActivity / libunity.so is ever loaded.
 *
 * This completely prevents Unity3D engine from calling SensorManager.getSensorList()
 * prior to explicit user consent (fixing TapTap privacy compliance item #1).
 */
public class PrivacySplashActivity extends Activity {
    private static final String PREFS_NAME = "waterturn_privacy_prefs";
    private static final String KEY_ACCEPTED = "privacy_accepted_v1";

    private static final String SUMMARY_TEXT =
            "欢迎游玩《转潮》（开发者：lkkkll的工作室）！\n\n" +
            "在您进入游戏前，请务必仔细阅读《用户协议与隐私政策》：\n" +
            "1. 本游戏为单机像素解谜游戏，无需注册登录，游戏进度仅保存在您的本地设备中。\n" +
            "2. 在您点击【同意并继续】前，本应用不会启动 Unity 引擎传感器检测，也不会初始化任何第三方广告或统计 SDK。\n" +
            "3. 为保障游戏正常运行及提供“观看激励视频解锁本关提示”功能，您同意后将启用以下第三方 SDK：\n" +
            "   · Unity3D 引擎框架（用于 2D 画面渲染、音频与基础设备适配）\n" +
            "   · TapADN / Dirichlet 广告 SDK（仅用于您主动点击获取提示时展示激励视频广告）\n" +
            "4. 点击下方【查看完整《隐私政策》与第三方 SDK 清单】可随时查阅详细条款。若您不同意，请点击【不同意并退出】。";

    private static final String FULL_POLICY_TEXT =
            "《转潮》隐私政策\n" +
            "更新日期：2026年12月16日\n" +
            "生效日期：2026年12月16日\n" +
            "开发者名称：lkkkll的工作室（个人开发者）\n" +
            "联系邮箱：3512145578@qq.com\n\n" +
            "一、我们如何收集和使用您的个人信息\n" +
            "《转潮》是一款单机解谜游戏，不需要您注册账号，我们不会主动收集您的姓名、身份证号、手机号、通讯录、相册或精确位置信息。您的关卡进度与设置仅存储在本地设备中。\n\n" +
            "二、接入第三方 SDK 情况说明\n" +
            "为保障游戏稳定运行以及提供免费激励视频提示功能，在您明确同意本隐私政策后，本应用将接入以下第三方 SDK：\n\n" +
            "1. Unity3D 引擎框架\n" +
            "· 开发者名称：Unity Technologies（优美缔软件（上海）有限公司）\n" +
            "· 使用目的：游戏核心图形渲染、音频播放、横屏显示及基础运行环境适配\n" +
            "· 使用场景：游戏启动后全程运行\n" +
            "· 调用权限说明：无敏感系统权限（仅读取基础网络状态与设备显示参数）\n" +
            "· 个人信息收集类型及方式：通过系统 API 自动读取设备型号、操作系统版本、屏幕分辨率及基础传感器列表（仅用于引擎初始化与屏幕方向适配，不会上传或用于追踪）\n" +
            "· 收集频次与时机：仅在您同意本隐私政策并启动游戏引擎时初始化读取一次\n" +
            "· 隐私政策链接：https://unity.com/legal/privacy-policy\n\n" +
            "2. TapADN（Dirichlet）广告联盟 SDK\n" +
            "· 开发者名称：易玩（上海）网络科技有限公司\n" +
            "· 使用目的：为您提供自愿观看的激励视频广告（观看后解锁当前关卡全部提示）及广告反作弊\n" +
            "· 使用场景：仅在您同意隐私政策后初始化预加载，并在您主动点击“观看激励视频·解锁本关提示”时展示广告\n" +
            "· 调用权限说明：访问网络（INTERNET）、获取网络状态（ACCESS_NETWORK_STATE）、获取 Wi-Fi 状态（ACCESS_WIFI_STATE）\n" +
            "· 个人信息收集类型及方式：通过 SDK 自动收集设备基础信息（设备品牌、型号、系统版本、分辨率、匿名设备标识符 OAID）、网络类型及广告交互记录（展示、点击），用于广告投放、频次控制与反作弊\n" +
            "· 收集频次与时机：仅在您同意本隐私政策后初始化，以及您请求/观看激励视频广告时触发\n" +
            "· 隐私政策链接：https://ssp.dirichlet.cn/docs/\n\n" +
            "三、您的权利与联系方式\n" +
            "您可以通过卸载应用清除全部本地存档数据。如您对本隐私政策有任何疑问、意见或建议，请通过邮箱 3512145578@qq.com 与我们联系，我们将在 15 个工作日内回复处理。";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        SharedPreferences prefs = getSharedPreferences(PREFS_NAME, MODE_PRIVATE);
        if (prefs.getBoolean(KEY_ACCEPTED, false)) {
            launchUnityAndFinish();
            return;
        }

        showConsentView();
    }

    private void showConsentView() {
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setGravity(Gravity.CENTER);
        root.setBackgroundColor(Color.parseColor("#07141E"));
        int padH = dp(24);
        int padV = dp(12);
        root.setPadding(padH, padV, padH, padV);

        int screenW = getResources().getDisplayMetrics().widthPixels;
        int cardW = Math.min(dp(560), (int) (screenW * 0.86f));
        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setBackgroundColor(Color.parseColor("#0E2433"));
        int cardPad = dp(16);
        card.setPadding(cardPad, cardPad, cardPad, cardPad);
        LinearLayout.LayoutParams cardLp = new LinearLayout.LayoutParams(
                cardW, LinearLayout.LayoutParams.MATCH_PARENT);
        card.setLayoutParams(cardLp);

        TextView title = new TextView(this);
        title.setText("《转潮》用户协议与隐私政策提示");
        title.setTextColor(Color.parseColor("#8EFCF4"));
        title.setTextSize(TypedValue.COMPLEX_UNIT_SP, 18);
        title.setGravity(Gravity.CENTER);
        title.setPadding(0, 0, 0, dp(8));
        card.addView(title);

        ScrollView scroll = new ScrollView(this);
        LinearLayout.LayoutParams scrollLp = new LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT, 0, 1f);
        scroll.setLayoutParams(scrollLp);
        scroll.setBackgroundColor(Color.parseColor("#091924"));
        scroll.setPadding(dp(12), dp(8), dp(12), dp(8));

        TextView body = new TextView(this);
        body.setText(SUMMARY_TEXT);
        body.setTextColor(Color.parseColor("#E4F2F8"));
        body.setTextSize(TypedValue.COMPLEX_UNIT_SP, 13.5f);
        body.setLineSpacing(dp(3), 1.0f);
        scroll.addView(body);
        card.addView(scroll);

        TextView fullPolicyLink = new TextView(this);
        fullPolicyLink.setText("查看完整《隐私政策》与第三方 SDK 情况说明 >>");
        fullPolicyLink.setTextColor(Color.parseColor("#FFE28A"));
        fullPolicyLink.setTextSize(TypedValue.COMPLEX_UNIT_SP, 13.5f);
        fullPolicyLink.setGravity(Gravity.CENTER);
        fullPolicyLink.setPadding(0, dp(12), 0, dp(14));
        fullPolicyLink.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                showFullPolicyDialog();
            }
        });
        card.addView(fullPolicyLink);

        LinearLayout btnRow = new LinearLayout(this);
        btnRow.setOrientation(LinearLayout.HORIZONTAL);
        btnRow.setGravity(Gravity.CENTER);

        Button declineBtn = new Button(this);
        declineBtn.setText("不同意并退出");
        declineBtn.setTextColor(Color.parseColor("#F5EBEB"));
        declineBtn.setBackgroundColor(Color.parseColor("#4A2C30"));
        LinearLayout.LayoutParams btnLp1 = new LinearLayout.LayoutParams(0, dp(44), 1f);
        btnLp1.rightMargin = dp(12);
        declineBtn.setLayoutParams(btnLp1);
        declineBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                finishAffinity();
            }
        });

        Button acceptBtn = new Button(this);
        acceptBtn.setText("同意并继续");
        acceptBtn.setTextColor(Color.WHITE);
        acceptBtn.setBackgroundColor(Color.parseColor("#22727A"));
        LinearLayout.LayoutParams btnLp2 = new LinearLayout.LayoutParams(0, dp(44), 1f);
        acceptBtn.setLayoutParams(btnLp2);
        acceptBtn.setOnClickListener(new View.OnClickListener() {
            @Override
            public void onClick(View v) {
                getSharedPreferences(PREFS_NAME, MODE_PRIVATE)
                        .edit()
                        .putBoolean(KEY_ACCEPTED, true)
                        .apply();
                launchUnityAndFinish();
            }
        });

        btnRow.addView(declineBtn);
        btnRow.addView(acceptBtn);
        card.addView(btnRow);

        root.addView(card);
        setContentView(root);
    }

    private void showFullPolicyDialog() {
        ScrollView sv = new ScrollView(this);
        sv.setPadding(dp(18), dp(12), dp(18), dp(12));
        TextView tv = new TextView(this);
        tv.setText(FULL_POLICY_TEXT);
        tv.setTextSize(TypedValue.COMPLEX_UNIT_SP, 13f);
        tv.setLineSpacing(dp(3), 1.0f);
        sv.addView(tv);

        new AlertDialog.Builder(this)
                .setTitle("《转潮》隐私政策与第三方 SDK 清单")
                .setView(sv)
                .setPositiveButton("我知道了", null)
                .show();
    }

    private void launchUnityAndFinish() {
        Intent intent = new Intent(this, resolveUnityActivityClass());
        intent.addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION);
        startActivity(intent);
        finish();
        overridePendingTransition(0, 0);
    }

    private Class<?> resolveUnityActivityClass() {
        String[] candidates = new String[] {
                "com.unity3d.player.UnityPlayerActivity",
                "com.unity3d.player.UnityPlayerGameActivity"
        };
        for (String name : candidates) {
            try {
                return Class.forName(name);
            } catch (ClassNotFoundException ignored) {
            }
        }
        throw new IllegalStateException("Unity player activity class not found.");
    }

    private int dp(int value) {
        return (int) TypedValue.applyDimension(
                TypedValue.COMPLEX_UNIT_DIP, value, getResources().getDisplayMetrics());
    }
}

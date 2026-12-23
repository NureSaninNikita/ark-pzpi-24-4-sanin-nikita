package ua.nure.shelter

import android.app.Activity
import android.os.Bundle
import android.widget.*
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors
import org.json.*

class MainActivity : Activity() {
    private val worker = Executors.newSingleThreadExecutor()
    private lateinit var panel: LinearLayout
    private lateinit var status: TextView
    private var token = ""
    private var busy = false
    private var owner = 0

    override fun onCreate(state: Bundle?) {
        super.onCreate(state)
        panel = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(44,72,44,52)
        }
        setContentView(ScrollView(this).apply { addView(panel) })
        login()
    }

    private fun title(value:String) {
        panel.removeAllViews()
        panel.addView(TextView(this).apply {
            text = value
            textSize = 25f
            setTextColor(0xff14594b.toInt())
        })
        status = TextView(this)
        panel.addView(status)
    }

    private fun field(label:String) = EditText(this).also {
        it.hint = label
        panel.addView(it)
    }

    private fun button(label:String, action:()->Unit) {
        panel.addView(Button(this).apply {
            text = label
            isAllCaps = false
            setOnClickListener { if (!busy) action() }
        })
    }

    private fun request(path:String, method:String="GET", data:JSONObject?=null):String {
        val conn = URL("http://10.0.2.2:5085/api/"+path).openConnection() as HttpURLConnection
        try {
            conn.requestMethod = method
            conn.connectTimeout = 5000
            conn.readTimeout = 8000
            conn.instanceFollowRedirects = false
            if(token.isNotEmpty()) conn.setRequestProperty("Authorization","Bearer "+token)
            if(data!=null) {
                conn.doOutput = true
                conn.setRequestProperty("Content-Type","application/json")
                conn.outputStream.use { it.write(data.toString().toByteArray()) }
            }
            if(conn.responseCode !in 200..299) error("HTTP "+conn.responseCode)
            return conn.inputStream.bufferedReader().use { it.readText() }
        } finally { conn.disconnect() }
    }

    private fun call(job:()->String, success:(String)->Unit) {
        busy = true
        status.text = "Завантаження…"
        worker.execute {
            val result = runCatching { job() }
            runOnUiThread {
                if(!isDestroyed) {
                    busy = false
                    status.text = ""
                    result.onSuccess(success).onFailure {
                        status.text = "Помилка: "+it.message+". Перевірте вхід і сервер."
                    }
                }
            }
        }
    }

    private fun login() {
        token = ""
        title("ShelterCare · Волонтер")
        val name = field("Логін")
        val pass = field("Пароль")
        pass.inputType = 129
        button("Увійти") {
            val data = JSONObject().put("login",name.text.toString()).put("password",pass.text.toString())
            call({request("auth/login","POST",data)}) {
                val response = JSONObject(it)
                val user = response.getJSONObject("user")
                if(user.getString("role")!="volunteer") status.text = "Використайте обліковий запис волонтера"
                else {
                    owner = user.getInt("id")
                    token = response.getString("token")
                    refresh()
                }
            }
        }
    }

    private fun refresh() {
        title("Мої завдання")
        button("Оновити") { refresh() }
        button("Вийти") { call({request("auth/logout","POST")}) { login() } }
        call({request("tasks")}) { raw ->
            val list = JSONArray(raw)
            if(list.length()==0) status.text = "Немає завдань"
            for(i in 0 until list.length()) showTask(list.getJSONObject(i))
        }
    }

    private fun showTask(task:JSONObject) {
        val id = task.getInt("id")
        val done = task.getBoolean("done")
        val key = "task-$owner-$id"
        val draft = getSharedPreferences("draft", MODE_PRIVATE)
        panel.addView(TextView(this).apply {
            textSize = 18f
            text = "\n#"+id+"  "+task.getString("title")+"\n"+when {
                !task.isNull("confirmedAt") -> "Підтверджено"
                done -> "Очікує підтвердження"
                else -> "До "+task.getString("dueAt")
            }
        })
        if(done) return
        val note = field("Спостереження")
        note.setText(draft.getString(key,""))
        button("Зберегти чернетку на пристрої") {
            draft.edit().putString(key,note.text.toString()).apply()
            status.text = "Чернетку збережено"
        }
        button("Надіслати спостереження") {
            val value = note.text.toString().trim()
            if(value.length !in 1..500) status.text = "Введіть 1–500 символів"
            else {
                draft.edit().putString(key,value).apply()
                val body = JSONObject().put("stayId",task.getInt("stayId")).put("note",value)
                call({request("observations","POST",body)}) {
                    draft.edit().remove(key).apply()
                    note.setText("")
                    status.text = "Спостереження надіслано"
                }
            }
        }
        val checked = CheckBox(this).apply { text = "Воду перевірено" }
        panel.addView(checked)
        button("Завершити завдання") {
            if(!checked.isChecked || note.text.isNotBlank()) status.text = "Надішліть введену нотатку та позначте перевірку"
            else call({request("tasks/$id/complete","PUT")}) { refresh() }
        }
    }
    override fun onDestroy() { worker.shutdownNow(); super.onDestroy() }
}
